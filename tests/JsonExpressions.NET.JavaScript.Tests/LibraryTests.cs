using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Acornima;
using Jint;
using Jint.Runtime;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class LibraryTests
{
    private const string CountsLoads = "globalThis.loads = (globalThis.loads ?? 0) + 1; exports.value = 1;";

    // The language loads each library once when it is created, where there are no variables. A library that must fail
    // only in an expression stops there, and goes on in an expression whose context has this variable.
    private const string OnlyInExpression = "if (typeof inExpression === 'undefined') { exports.loaded = 1; return; } ";

    private const string FailsAfterExporting = "exports.value = 1; throw new TypeError('Not ready.');";

    private static readonly ExpressionContext _inExpression = new ExpressionContext()
        .WithNode("inExpression", true);

    private static readonly string[] _catchingExpressions =
    [
        "shop",
        "try { shop; } catch { 'caught'; }",
        "(() => { try { shop; } finally { return 'finally'; } })()",
        "(async () => { try { shop; } catch { return 'caught'; } })()",
    ];

    [Theory]
    [InlineData("exports.double = value => value * 2;", "shop.double(21)")]
    [InlineData("module.exports = { double: value => value * 2 };", "shop.double(21)")]
    [InlineData("module.exports = value => value * 2;", "shop(21)")]
    [InlineData("this.double = value => value * 2;", "shop.double(21)")]
    [InlineData("exports.double = value => value * 2; return;", "shop.double(21)")]
    [InlineData("'use strict'; exports.double = function () { return (() => this)() ? 42 : 0; };", "shop.double()")]
    [InlineData("exports.double = value => value * 2; // the end", "shop.double(21)")]
    [InlineData("exports.double = value => value * 2;\n//# sourceMappingURL=shop.js.map", "shop.double(21)")]
    [InlineData("\uFEFFexports.double = value => value * 2;", "shop.double(21)")]
    public void Evaluate_LibraryText_IsUsableByItsName(string text, string expression)
    {
        Assert.Equal("42", Evaluate(expression, BuildLanguage(text)));
    }

    [Fact]
    public void Evaluate_UmdLibrary_UsesModuleExports()
    {
        const string text =
            """
            (function (root, factory) {
                typeof exports === 'object' && typeof module !== 'undefined' ? module.exports = factory() :
                typeof define === 'function' && define.amd ? define(factory) :
                root.internalName = factory();
            })(this, function () {
                'use strict';
                function shop(value) { return value * 2; }
                shop.version = '1.2.3';
                return shop;
            });
            """;

        Assert.Equal(
            """[42,"1.2.3","undefined"]""",
            Evaluate("[shop(21), shop.version, typeof internalName]", BuildLanguage(text)));
    }

    [Theory]
    [InlineData("var shop = 1;")]
    [InlineData("var shop = (function () { return { a: 1 }; })();")]
    [InlineData("// Nothing")]
    public void Build_LibraryWithoutExports_ThrowsNamingTheLibrary(string text)
    {
        Exception cause = BuildExpectingRefusedLibrary(text);

        Assert.Equal(
            "The library does not export anything. It must set module.exports or add to exports, as a UMD or CommonJS "
            + "file does.",
            Assert.IsType<InvalidOperationException>(cause).Message);
    }

    [Fact]
    public void Evaluate_LibraryNotRead_NeverRuns()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText(OnlyInExpression + "while (true) {}"))
            .WithLibraries("broken", JavaScriptLibrary.FromText(OnlyInExpression + "throw new Error();"));

        JavaScriptExpressionLanguage language = testCode.BuildLanguage();

        Assert.Equal("""["inExpression"]""", Evaluate("Object.keys({ ...globalThis })", language, _inExpression));
        Assert.Equal("true", Evaluate("'shop' in globalThis", language, _inExpression));
    }

    [Fact]
    public void EvaluateJson_LibraryReadOften_RunsOnceInEachExpression()
    {
        string json =
            """
            [
                "${{ shop.value + shop.value + loads }}",
                "${{ typeof shop + loads }}",
                "${{ typeof loads }}"
            ]
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(json, new ExpressionContext(), BuildLanguage(CountsLoads));

        Assert.Equal("""[3,"object1","undefined"]""", result?.ToJsonString());
    }

    [Fact]
    public void EvaluateJson_ExpressionChangesLibrary_NextExpressionStartsAgain()
    {
        string json =
            """
            [
                "${{ shop.value = 2; shop.value }}",
                "${{ shop.value }}"
            ]
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(
            json,
            new ExpressionContext(),
            BuildLanguage("exports.value = 1;"));

        Assert.Equal("[2,1]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_LibraryReadsItsOwnNameWhileLoading_GetsWhatItHasExported()
    {
        const string text = "exports.first = 1; exports.second = shop.first + 1;";

        Assert.Equal("2", Evaluate("shop.second", BuildLanguage(text)));
    }

    [Fact]
    public void Evaluate_LibraryReadsAnotherLibraryAndAVariable_Works()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText("exports.total = () => tax.rate * order;"))
            .WithLibraries("tax", JavaScriptLibrary.FromText("exports.rate = 2;"));

        Assert.Equal(
            "42",
            Evaluate(
                "shop.total()",
                testCode.BuildLanguage(),
                new ExpressionContext()
                    .WithNode("order", 21)));
    }

    // The language loads them in the order of their names, so each of the two is once the one that is read first.
    [Theory]
    [InlineData("a")]
    [InlineData("z")]
    public void Evaluate_LibraryReadsAnotherLibraryAndAFunctionWhileLoading_Works(string otherName)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("twice", "value => value * 2")
            .WithLibraries("shop", JavaScriptLibrary.FromText($"exports.value = twice({otherName}.rate);"))
            .WithLibraries(otherName, JavaScriptLibrary.FromText("exports.rate = 21;"));

        Assert.Equal("42", Evaluate("shop.value", testCode.BuildLanguage()));
    }

    [Theory]
    [InlineData("var shop = 5; shop")]
    [InlineData("let shop = 5; shop")]
    [InlineData("const shop = 5; shop")]
    [InlineData("function shop() { return 5; } shop()")]
    [InlineData("shop = 5; shop")]
    [InlineData("shop = 4; shop++; shop")]
    [InlineData("typeof shop; shop = 5; shop")]
    [InlineData("(shop => shop)(5)")]
    public void EvaluateJson_ExpressionDeclaresOrAssignsName_ReplacesItForThatExpressionOnly(string expression)
    {
        JsonArray document =
        [
            "${{ " + expression + " }}",
            "${{ shop.value }}",
        ];

        JsonNode? result = TestEvaluator.EvaluateJson(
            document.ToJsonString(),
            new ExpressionContext(),
            BuildLanguage("exports.value = 1;"));

        Assert.Equal("[5,1]", result?.ToJsonString());
    }

    [Theory]
    [InlineData("shop = 5; typeof loads")]
    [InlineData("var shop = 5; typeof loads")]
    [InlineData("delete globalThis.shop; typeof loads")]
    public void Evaluate_NameReplacedBeforeItIsRead_LibraryNeverRuns(string expression)
    {
        Assert.Equal("\"undefined\"", Evaluate(expression, BuildLanguage(CountsLoads)));
    }

    // Each language keeps its own regex timeout, also for a library they share.
    [Fact]
    public void Evaluate_LibrarySharedByTwoLanguages_KeepsEachLanguagesOptions()
    {
        JavaScriptLibrary library = JavaScriptLibrary.FromText("exports.isMatch = text => /^(a+)+$/.test(text);");

        Assert.All([100, 300, 100], milliseconds =>
        {
            TimeSpan timeout = TimeSpan.FromMilliseconds(milliseconds);
            JavaScriptExpressionLanguageOptions options = new()
            {
                ExpressionTimeout = timeout,
            };
            TestCode testCode = new TestCode()
                .WithLibraries("shop", library);

            JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
                "${{ shop.isMatch('a'.repeat(40) + '!') }}",
                testCode.BuildLanguage(options));

            RegexMatchTimeoutException failure =
                Assert.IsType<RegexMatchTimeoutException>(exception.InnerException);
            Assert.Equal(timeout, failure.MatchTimeout);
            Assert.Equal("true", Evaluate("shop.isMatch('aaa')", testCode.BuildLanguage(options)));
        });
    }

    // The match runs while the library loads in the expression, and not in the language.
    [Fact]
    public void Evaluate_RegularExpressionNeverEndsWhileLibraryLoads_StopsAtExpressionTimeout()
    {
        TimeSpan expressionTimeout = TimeSpan.FromMilliseconds(200);
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = expressionTimeout,
        };

        AssertLoadingFailsWith<RegexMatchTimeoutException>(
            "exports.isMatch = /(a+)+$/.test('a'.repeat(40) + '!');",
            options,
            timeout => Assert.Equal(expressionTimeout, timeout.MatchTimeout));
    }

    [Fact]
    public void Parse_LibraryGivenToTwoLanguages_IsParsedOnce()
    {
        JavaScriptLibrary library = JavaScriptLibrary.FromText(
            "exports.value = 1;".PadRight(TestEvaluator.LongTextLength));
        TestCode testCode = new TestCode()
            .WithLibraries("shop", library);
        JsonExpressionEvaluator first = new(testCode.BuildLanguage());
        JsonExpressionEvaluator? second = null;

        long allocated = TestEvaluator.MeasureAllocation(
            () => second = new JsonExpressionEvaluator(testCode.BuildLanguage()));

        Assert.True(allocated < TestEvaluator.LongTextLength, $"Allocated {allocated} bytes.");
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Assert.All([first, second!], evaluator => Assert.Equal(
            "1",
            evaluator.EvaluateString("${{ shop.value }}", new ExpressionContext(), cancellationToken)?.ToJsonString()));
    }

    // The language puts a function around the text to parse it. The position is still one in the text as it was
    // given: the end of the text when a bracket is not closed, and the bracket when there is one too many.
    [Theory]
    [InlineData("var = ;", "Unexpected token '=' (1:5)")]
    [InlineData("\n var = ;", "Unexpected token '=' (2:6)")]
    [InlineData("exports.a = function () {", "Unexpected end of input (1:26)")]
    [InlineData("exports.a = 1;\nexports.b = {\n  c: 1", "Unexpected end of input (3:7)")]
    [InlineData("if (exports.a) return; exports.a = (", "Unexpected end of input (1:37)")]
    [InlineData("exports.a = 1; }", "Unexpected token '}' (1:16)")]
    [InlineData("exports.a = 1; } // comment", "Unexpected token '}' (1:16)")]
    public void Build_LibrarySyntaxError_GivesThePositionInItsOwnText(
        string text,
        string expectedMessage)
    {
        Exception cause = BuildExpectingRefusedLibrary(text);

        Assert.Equal(expectedMessage, Assert.IsType<SyntaxErrorException>(cause).Message);
    }

    [Theory]
    [InlineData("export default function shop() {}")]
    [InlineData("const a = 1; export { a };")]
    [InlineData("export * from 'other';")]
    [InlineData("import other from 'other'; other();")]
    public void Build_EsModule_ThrowsWithAdvice(string text)
    {
        Exception cause = BuildExpectingRefusedLibrary(text);

        Assert.Equal(
            "The library is an ES module, which is not supported. Use the library's UMD or CommonJS file instead.",
            Assert.IsType<InvalidOperationException>(cause).Message);
    }

    // The language loads a library without the expression's time limit, so that the slow first load of a large
    // library does not refuse it.
    [Fact]
    public void Build_LibraryLoadsLongerThanExpressionTimeout_Succeeds()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(100),
            MaxStatements = TestEvaluator.ManyStatements,
            MaxMemoryBytes = TestEvaluator.MuchMemory,
        };
        TestCode testCode = new TestCode()
            .WithLibraries(
                "shop",
                JavaScriptLibrary.FromText(TestEvaluator.LibraryThatLoadsFor300Milliseconds));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ shop.value }}",
            testCode.BuildLanguage(options));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("1", Evaluate("1", testCode.BuildLanguage(options)));
    }

    [Fact]
    public void Evaluate_LibraryAndLanguageNoLongerUsed_AreReleased()
    {
        WeakReference library = EvaluateWithNewLibrary();

        Assert.Equal(0, GarbageCollection.CountAlive(library));
    }

    // The library has the same limit as a function of the language: what is accepted can be called.
    [Fact]
    public void Evaluate_LibraryFunctionNestedAtTheDeepestLevel_CanBeCalled()
    {
        string deepest = "exports.isSet = " + TestEvaluator.NestedFunction(TestEvaluator.DeepestNesting) + ";";
        string deeper = "exports.isSet = " + TestEvaluator.NestedFunction(TestEvaluator.DeepestNesting + 1) + ";";
        JsonNode? result = null;

        Exception? unexpected = Workers.RunWithStack(
            TestEvaluator.LargeStack,
            () =>
            {
                result = TestEvaluator.EvaluateString("${{ shop.isSet(true) }}", BuildLanguage(deepest));
                BuildExpectingRefusedLibrary(deeper);
            });

        Assert.Null(unexpected);
        Assert.True(result?.GetValue<bool>());
    }

    [Theory]
    [InlineData("throw new TypeError('Not ready.');", "Not ready.")]
    [InlineData("missing.value;", "missing is not defined")]
    [InlineData("var other = require('other');", "require is not defined")]
    [InlineData("throw 'text';", "text")]
    public void Build_LibraryThrows_ThrowsNamingTheLibrary(string text, string expectedMessage)
    {
        Exception cause = BuildExpectingRefusedLibrary(text);

        Assert.Equal(expectedMessage, Assert.IsType<JavaScriptException>(cause).Message);
    }

    [Theory]
    [InlineData("try { shop; } catch { 'caught'; }")]
    [InlineData("(() => { try { shop; } finally { return 'finally'; } })()")]
    [InlineData("(async () => { try { shop; } catch { return 'caught'; } })()")]
    [InlineData("Promise.resolve().then(() => shop).catch(() => 'caught')")]
    public void Evaluate_ExpressionTriesToCatchLibraryFailure_StillThrowsNamingTheLibrary(string expression)
    {
        InvalidOperationException failure = EvaluateExpectingRefusedLibrary(
            expression,
            BuildLanguage(OnlyInExpression + FailsAfterExporting),
            _inExpression);

        Assert.Equal("JavaScript cannot use the library 'shop'.", failure.Message);
        Assert.IsType<JavaScriptException>(failure.InnerException);
    }

    // Jint has no module loader by default, and throws a .NET exception.
    [Fact]
    public void Build_LibraryImportsModuleWhileLoading_ThrowsNamingTheLibrary()
    {
        Exception cause = BuildExpectingRefusedLibrary("exports.a = 1; import('x');");

        Assert.IsType<InvalidOperationException>(cause, exactMatch: false);
    }

    // The second text spends the time in one regular expression.
    [Theory]
    [InlineData("while (true) {}")]
    [InlineData("/(a+)+$/.test('a'.repeat(40) + '!');")]
    public void Evaluate_LibraryLoadsPastExpressionTimeout_ThrowsTimeout(string text)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(200),
            MaxStatements = TestEvaluator.ManyStatements,
            ConfigureEngine = CatchClrExceptions,
        };

        AssertLoadingFailsWith<TimeoutException>(text, options);
    }

    [Fact]
    public void Evaluate_LibraryLoadsWithTooManyStatements_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxStatements = 1_000,
            ConfigureEngine = CatchClrExceptions,
        };

        AssertLoadingFailsWith<StatementsCountOverflowException>("while (true) {}", options);
    }

    [Fact]
    public void Evaluate_LibraryAllocatesTooMuchWhileLoading_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxMemoryBytes = 4L * 1024 * 1024,
            ConfigureEngine = CatchClrExceptions,
        };

        AssertLoadingFailsWith<MemoryLimitExceededException>(
            "var a = []; for (;;) a.push('x'.repeat(1000));",
            options);
    }

    [Fact]
    public void Evaluate_LibraryRecursesTooDeeplyWhileLoading_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = CatchClrExceptions,
        };

        AssertLoadingFailsWith<RecursionDepthOverflowException>(
            "(function f() { return f() + 1; })();",
            options);
    }

    // The loop before the read, the library and the loop after it are each within the limit, but not together.
    [Theory]
    [InlineData("LOOP; shop.a; LOOP; 1")]
    [InlineData("Promise.resolve().then(() => { LOOP; shop.a; LOOP; return 1; })")]
    [InlineData("({ toJSON() { LOOP; shop.a; LOOP; return 1; } })")]
    public void Evaluate_LoadingLibrary_DoesNotStartTheStatementLimitAgain(string expression)
    {
        const string loop = "for (let i = 0; i < 300; i++) { i; }";
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxStatements = 750,
        };
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText(loop + " exports.a = 1;"));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression.Replace("LOOP", loop, StringComparison.Ordinal) + " }}",
            testCode.BuildLanguage(options));

        Assert.IsType<StatementsCountOverflowException>(exception.InnerException);
        Assert.Equal("1", Evaluate("shop.a", testCode.BuildLanguage(options)));
    }

    [Fact]
    public void Evaluate_CallerCancelsWhileLibraryLoads_ThrowsOperationCanceled()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxStatements = TestEvaluator.ManyStatements,
            ConfigureEngine = CatchClrExceptions,
        };
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText(OnlyInExpression + "while (true) {}"));
        JsonExpressionEvaluator evaluator = new(testCode.BuildLanguage(options));
        using CancellationTokenSource caller = new(TimeSpan.FromMilliseconds(200));
        Stopwatch stopwatch = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString(
                "${{ try { shop; } catch { 'caught'; } }}",
                _inExpression,
                caller.Token));

        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    // Lodash gets the global object this way.
    [Fact]
    public void Build_LibraryCompilesTextToGetTheGlobalObject_NeedsTheDefaultEngineOptions()
    {
        const string text = "var root = Function('return this')(); exports.hasMath = root.Math === Math;";
        Action<Options>[] changes =
        [
            engineOptions => engineOptions.Host.StringCompilationAllowed = false,
            engineOptions => engineOptions.Strict(),
        ];

        Assert.Equal("true", Evaluate("shop.hasMath", BuildLanguage(text)));
        Assert.All(changes, change =>
        {
            JavaScriptExpressionLanguageOptions options = new()
            {
                ConfigureEngine = change,
            };

            BuildExpectingRefusedLibrary(text, options);
        });
    }

    [Theory]
    [InlineData("undefined")]
    [InlineData("__proto__")]
    [InlineData("class")]
    public void Build_LibraryNameReservedInJavaScript_ThrowsNamingTheLibrary(string name)
    {
        TestCode testCode = new TestCode()
            .WithLibraries(name, JavaScriptLibrary.FromText("exports.value = 1;"));

        Exception cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, name);
        Assert.Equal(
            $"The name '{name}' is reserved in JavaScript.",
            Assert.IsType<ArgumentException>(cause).Message);
    }

    // Not inlined, so no local variable of the test keeps the library alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference EvaluateWithNewLibrary()
    {
        JavaScriptLibrary library = JavaScriptLibrary.FromText("exports.value = 1;");
        TestCode testCode = new TestCode()
            .WithLibraries("shop", library);
        Evaluate("shop.value", testCode.BuildLanguage());

        return new WeakReference(library);
    }

    // The language has the library 'shop' with the text.
    private static JavaScriptExpressionLanguage BuildLanguage(
        string text,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        return new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText(text))
            .BuildLanguage(options);
    }

    private static string Evaluate(
        string expression,
        JavaScriptExpressionLanguage language,
        ExpressionContext? expressionContext = null)
    {
        return TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            language,
            expressionContext)?.ToJsonString() ?? "null";
    }

    private static InvalidOperationException EvaluateExpectingRefusedLibrary(
        string expression,
        JavaScriptExpressionLanguage language,
        ExpressionContext expressionContext)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            language,
            expressionContext);

        return Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    // The library 'shop' has the text.
    private static Exception BuildExpectingRefusedLibrary(
        string text,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText(text));

        return TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "shop", options);
    }

    // The library fails only in an expression. Also for expressions that try to catch the failure.
    private static void AssertLoadingFailsWith<TInnerException>(
        string text,
        JavaScriptExpressionLanguageOptions options,
        Action<TInnerException>? inspect = null)
        where TInnerException : Exception
    {
        JavaScriptExpressionLanguage withLibrary = BuildLanguage(OnlyInExpression + text, options);

        Assert.All(_catchingExpressions, expression =>
        {
            JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
                "${{ " + expression + " }}",
                withLibrary,
                _inExpression);

            TInnerException failure = Assert.IsType<TInnerException>(exception.InnerException, exactMatch: false);
            inspect?.Invoke(failure);
        });
    }

    // Lets expressions catch every .NET exception that Jint allows them to.
    private static void CatchClrExceptions(Options engineOptions)
    {
        engineOptions.CatchClrExceptions();
    }
}
