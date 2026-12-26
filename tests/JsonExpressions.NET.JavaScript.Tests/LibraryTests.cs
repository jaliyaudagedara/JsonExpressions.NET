using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Jint;
using Jint.Runtime;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class LibraryTests
{
    private const string CountsLoads = "globalThis.loads = (globalThis.loads ?? 0) + 1; exports.value = 1;";

    private const string FailsAfterExporting = "exports.value = 1; throw new TypeError('Not ready.');";

    // The parser needs more stack than there is.
    private const string RunsOutOfStackAfterExporting = "exports.a = 1; eval('['.repeat(200_000)); exports.b = 2;";

    // Jint has no module loader by default, and throws a .NET exception.
    private const string ImportsAfterExporting = "exports.a = 1; import('x'); exports.b = 2;";

    // Long enough that parsing it allocates far more than anything else in an evaluation.
    private const int LongTextLength = 1_000_000;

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
    public void Evaluate_LibraryText_IsUsableByItsContextName(string source, string expression)
    {
        Assert.Equal("42", Evaluate(expression, WithLibrary(source)));
    }

    [Fact]
    public void Evaluate_UmdLibrary_UsesModuleExports()
    {
        const string source =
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
            Evaluate("[shop(21), shop.version, typeof internalName]", WithLibrary(source)));
    }

    [Theory]
    [InlineData("null", "null")]
    [InlineData("0", "0")]
    [InlineData("undefined", "null")]
    [InlineData("{}", "{}")]
    public void Evaluate_ModuleExportsReplaced_GivesThatValue(string exported, string expectedJson)
    {
        Assert.Equal(expectedJson, Evaluate("shop", WithLibrary($"module.exports = {exported};")));
    }

    [Theory]
    [InlineData("var shop = 1;")]
    [InlineData("var shop = (function () { return { a: 1 }; })();")]
    [InlineData("// Nothing")]
    public void Evaluate_LibraryWithoutExports_ThrowsNamingTheLibrary(string source)
    {
        ArgumentException failure = EvaluateExpectingArgumentException("shop", WithLibrary(source));

        Assert.Equal(
            "The context library 'shop' does not export anything. It must set module.exports or add to exports, as a "
            + "UMD or CommonJS file does.",
            failure.Message);
        Assert.Null(failure.InnerException);
    }

    [Fact]
    public void Evaluate_LibraryNotRead_NeverRuns()
    {
        ExpressionContext context = WithLibrary("while (true) {}")
            .WithLibrary("broken", ExpressionLibrary.FromText("throw new Error();"))
            .WithData("order", 1);

        Assert.Equal("""["order"]""", Evaluate("Object.keys({ ...globalThis })", context));
        Assert.Equal("true", Evaluate("'shop' in globalThis", context));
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

        JsonNode? result = TestEvaluator.EvaluateJson(json, WithLibrary(CountsLoads));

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

        JsonNode? result = TestEvaluator.EvaluateJson(json, WithLibrary("exports.value = 1;"));

        Assert.Equal("[2,1]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_LibraryReadsItsOwnNameWhileLoading_GetsWhatItHasExported()
    {
        const string source = "exports.first = 1; exports.second = shop.first + 1;";

        Assert.Equal("2", Evaluate("shop.second", WithLibrary(source)));
    }

    [Fact]
    public void Evaluate_LibraryReadsAnotherLibraryAndData_Works()
    {
        ExpressionContext context = WithLibrary("exports.total = () => tax.rate * order;")
            .WithLibrary("tax", ExpressionLibrary.FromText("exports.rate = 2;"))
            .WithData("order", 21);

        Assert.Equal("42", Evaluate("shop.total()", context));
    }

    [Fact]
    public void Evaluate_FunctionCallsLibrary_Works()
    {
        ExpressionContext context = WithLibrary("exports.double = value => value * 2;")
            .WithFunction("quadruple", "value => shop.double(shop.double(value))");

        Assert.Equal("8", Evaluate("quadruple(2)", context));
    }

    [Fact]
    public void Evaluate_FunctionSourceReadsLibraryWhileCreated_Fails()
    {
        ExpressionContext context = WithLibrary("exports.double = value => value * 2;")
            .WithFunction("double", "shop.double");

        ArgumentException failure = EvaluateExpectingArgumentException("1", context);

        Assert.Equal("The context function 'double' cannot be given to JavaScript.", failure.Message);
        AssertJavaScriptError("ReferenceError", failure);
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

        JsonNode? result = TestEvaluator.EvaluateJson(document.ToJsonString(), WithLibrary("exports.value = 1;"));

        Assert.Equal("[5,1]", result?.ToJsonString());
    }

    [Theory]
    [InlineData("shop = 5; typeof loads")]
    [InlineData("var shop = 5; typeof loads")]
    [InlineData("delete globalThis.shop; typeof loads")]
    public void Evaluate_NameReplacedBeforeItIsRead_LibraryNeverRuns(string expression)
    {
        Assert.Equal("\"undefined\"", Evaluate(expression, WithLibrary(CountsLoads)));
    }

    [Fact]
    public void Evaluate_OneLibraryUnderTwoNames_BothWork()
    {
        ExpressionContext context = WithTwoNames("exports.value = 21;");

        Assert.Equal("42", Evaluate("first.value + second.value", context));
    }

    [Theory]
    [InlineData("first")]
    [InlineData("second")]
    public void Evaluate_OneFailingLibraryUnderTwoNames_ErrorUsesTheNameThatWasRead(string name)
    {
        ArgumentException failure = EvaluateExpectingArgumentException(name, WithTwoNames(FailsAfterExporting));

        Assert.Equal($"The context library '{name}' cannot be given to JavaScript.", failure.Message);
    }

    [Fact]
    public void Evaluate_OneInvalidLibraryInTwoContexts_ErrorUsesTheNameInTheContext()
    {
        ExpressionLibrary library = ExpressionLibrary.FromText("var = ;");

        Assert.All(["first", "second"], name =>
        {
            ArgumentException failure = EvaluateExpectingArgumentException(
                "1",
                new ExpressionContext().WithLibrary(name, library));

            Assert.Equal($"The context library '{name}' cannot be given to JavaScript.", failure.Message);
        });
    }

    // Each language keeps its own regex timeout, also for a script they share.
    [Fact]
    public void Evaluate_LibrarySharedByTwoLanguages_KeepsEachLanguagesOptions()
    {
        ExpressionContext context = WithLibrary("exports.isMatch = text => /^(a+)+$/.test(text);");

        Assert.All([100, 300, 100], milliseconds =>
        {
            TimeSpan timeout = TimeSpan.FromMilliseconds(milliseconds);
            JavaScriptExpressionLanguageOptions options = new()
            {
                ExpressionTimeout = timeout,
            };

            JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
                "${{ shop.isMatch('a'.repeat(40) + '!') }}",
                options,
                context);

            TimeoutException failure = Assert.IsType<TimeoutException>(exception.InnerException);
            Assert.Contains(timeout.ToString(), failure.Message, StringComparison.Ordinal);
        });
        Assert.Equal("true", Evaluate("shop.isMatch('aaa')", context));
    }

    // The expression does not read the library: text that cannot be parsed fails every expression.
    [Theory]
    [InlineData("var = ;")]
    [InlineData("exports.a = 1; /* open")]
    [InlineData("exports.a = {")]
    [InlineData("import.meta")]
    public void Evaluate_LibrarySyntaxError_ThrowsNamingTheLibrary(string source)
    {
        ArgumentException failure = EvaluateExpectingArgumentException("1", WithLibrary(source));

        Assert.Equal("The context library 'shop' cannot be given to JavaScript.", failure.Message);
        AssertJavaScriptError("SyntaxError", failure);
    }

    [Theory]
    [InlineData("var = ;", "1:5")]
    [InlineData("\n var = ;", "2:6")]
    public void Evaluate_LibrarySyntaxError_GivesThePositionInItsOwnText(string source, string expectedPosition)
    {
        ArgumentException failure = EvaluateExpectingArgumentException("1", WithLibrary(source));

        Assert.Equal($"Unexpected token '=' (<anonymous>:{expectedPosition})", failure.InnerException?.Message);
    }

    [Theory]
    [InlineData("export default function shop() {}")]
    [InlineData("const a = 1; export { a };")]
    [InlineData("export * from 'other';")]
    [InlineData("import other from 'other'; other();")]
    public void Evaluate_EsModule_ThrowsWithAdvice(string source)
    {
        ArgumentException failure = EvaluateExpectingArgumentException("1", WithLibrary(source));

        Assert.Equal(
            "The context library 'shop' is an ES module, which is not supported. Use the library's UMD or CommonJS "
            + "file instead.",
            failure.Message);
    }

    [Theory]
    [InlineData("}); globalThis.ran = true; (function () {")]
    [InlineData("}), globalThis.ran = true, (function () {")]
    [InlineData("})(globalThis.ran = true), (function () {")]
    [InlineData("} + function () {")]
    public void Evaluate_LibraryTextEndsTheFunctionAroundIt_ThrowsNamingTheLibrary(string source)
    {
        ArgumentException failure = EvaluateExpectingArgumentException("1", WithLibrary(source));

        Assert.Equal(
            "The context library 'shop' is not one complete script. It probably has a closing brace without an "
            + "opening one.",
            failure.Message);
    }

    [Theory]
    [InlineData("var = ;")]
    [InlineData("export default 1;")]
    [InlineData("}); (function () {")]
    public void Parse_InvalidTextAgain_IsNotParsedAgain(string source)
    {
        ExpressionLibrary library = ExpressionLibrary.FromText(source.PadRight(LongTextLength));
        Assert.Throws<ArgumentException>(() => LibraryParser.Parse("shop", library));

        long allocated = MeasureAllocation(
            () => Assert.Throws<ArgumentException>(() => LibraryParser.Parse("shop", library)));

        Assert.True(allocated < LongTextLength, $"Allocated {allocated} bytes.");
    }

    // More levels than Jint allows, on a stack that is large enough for them.
    [Fact]
    public void Parse_TextNestedTooDeeplyAgain_IsNotParsedAgain()
    {
        const int depth = 300;
        string source = "exports.a = " + new string('[', depth) + new string(']', depth) + ";";
        ExpressionLibrary library = ExpressionLibrary.FromText(source.PadRight(LongTextLength));
        long allocated = 0;

        Exception? unexpected = RunWithStack(64 * 1024 * 1024, () =>
        {
            Assert.Throws<ArgumentException>(() => LibraryParser.Parse("shop", library));
            allocated = MeasureAllocation(
                () => Assert.Throws<ArgumentException>(() => LibraryParser.Parse("shop", library)));
        });

        Assert.Null(unexpected);
        Assert.True(allocated < LongTextLength, $"Allocated {allocated} bytes.");
    }

    [Fact]
    public void Parse_TooLittleStackTheFirstTime_IsParsedAgain()
    {
        const int depth = 200;
        ExpressionLibrary library = ExpressionLibrary.FromText(
            "exports.a = " + new string('[', depth) + new string(']', depth) + ";");

        Exception? first = RunWithStack(128 * 1024, () => LibraryParser.Parse("shop", library));
        Exception? second = RunWithStack(64 * 1024 * 1024, () => LibraryParser.Parse("shop", library));

        Assert.IsType<InsufficientExecutionStackException>(Assert.IsType<ArgumentException>(first).InnerException);
        Assert.Null(second);
    }

    [Fact]
    public void Evaluate_ParsingTakesLongerThanExpressionTimeout_Succeeds()
    {
        string source = string.Concat(Enumerable.Repeat("(function (a) { return a + 1; });", 200_000));
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(200),
        };

        Assert.Equal("1", Evaluate("1", WithLibrary(source), options));
    }

    [Fact]
    public void Evaluate_LibraryNoLongerUsed_IsReleased()
    {
        WeakReference library = EvaluateWithNewLibrary();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(library.IsAlive);
    }

    [Fact]
    public void Evaluate_CancelledToken_LibraryIsNotParsed()
    {
        IExpressionLanguage language = new JavaScriptExpressionLanguage();
        ExpressionContext context = WithLibrary("exports.a = 1;".PadRight(LongTextLength));

        long allocated = MeasureAllocation(() => Assert.ThrowsAny<OperationCanceledException>(
            () => language.Evaluate("1", context, new CancellationToken(canceled: true))));

        Assert.True(allocated < LongTextLength, $"Allocated {allocated} bytes.");
    }

    [Fact]
    public void Evaluate_LibraryTextNestedTooDeeply_ThrowsNamingTheLibrary()
    {
        const int depth = 200_000;
        string source = "exports.a = " + new string('[', depth) + new string(']', depth) + ";";

        ArgumentException failure = EvaluateExpectingArgumentException("1", WithLibrary(source));

        Assert.Equal("The context library 'shop' cannot be given to JavaScript.", failure.Message);
        Assert.NotNull(failure.InnerException);
    }

    [Theory]
    [InlineData("throw new TypeError('Not ready.');", "TypeError", "Not ready.")]
    [InlineData("missing.value;", "ReferenceError", "missing is not defined")]
    [InlineData("var other = require('other');", "ReferenceError", "require is not defined")]
    [InlineData("throw 'text';", null, "text")]
    [InlineData("throw undefined;", null, "undefined")]
    public void Evaluate_LibraryThrows_ThrowsNamingTheLibrary(
        string source,
        string? expectedErrorName,
        string expectedMessage)
    {
        ArgumentException failure = EvaluateExpectingArgumentException("shop", WithLibrary(source));

        Assert.Equal("The context library 'shop' cannot be given to JavaScript.", failure.Message);
        AssertJavaScriptError(expectedErrorName, failure);
        Assert.Equal(expectedMessage, failure.InnerException?.Message);
    }

    [Theory]
    [InlineData("try { shop; } catch { 'caught'; }")]
    [InlineData("(() => { try { shop; } finally { return 'finally'; } })()")]
    [InlineData("(async () => { try { shop; } catch { return 'caught'; } })()")]
    [InlineData("Promise.resolve().then(() => shop).catch(() => 'caught')")]
    public void Evaluate_ExpressionTriesToCatchLibraryFailure_StillThrowsNamingTheLibrary(string expression)
    {
        ArgumentException failure = EvaluateExpectingArgumentException(expression, WithLibrary(FailsAfterExporting));

        Assert.Equal("The context library 'shop' cannot be given to JavaScript.", failure.Message);
        AssertJavaScriptError("TypeError", failure);
    }

    // CatchClrExceptions lets an expression go on after the failure. The first failure for too little stack is .NET's
    // own exception, which does not name the library.
    [Theory]
    [InlineData(FailsAfterExporting, "[true,true,true]")]
    [InlineData("var shop = 1;", "[true,true,true]")]
    [InlineData(ImportsAfterExporting, "[true,true,true]")]
    [InlineData(RunsOutOfStackAfterExporting, "[false,true,true]")]
    public void Evaluate_ExpressionCaughtLibraryFailure_NextReadFailsAgain(string source, string expectedNamesLibrary)
    {
        const string expression =
            """
            [1, 2, 3].map(() => {
                try { return typeof shop; } catch (error) { return error.message.includes('shop'); }
            })
            """;

        Assert.Equal(expectedNamesLibrary, Evaluate(expression, WithLibrary(source), WithCatchClrExceptions()));
    }

    [Fact]
    public void Evaluate_LibraryImportsModuleWhileLoading_ThrowsNamingTheLibrary()
    {
        ArgumentException failure = EvaluateExpectingArgumentException("shop", WithLibrary(ImportsAfterExporting));

        Assert.Equal("The context library 'shop' cannot be given to JavaScript.", failure.Message);
        Assert.IsType<InvalidOperationException>(failure.InnerException, exactMatch: false);
    }

    [Fact]
    public void Evaluate_LibraryRunsOutOfStack_ExceptionKeepsItsType()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ shop }}",
            context: WithLibrary(RunsOutOfStackAfterExporting));

        Assert.IsType<InsufficientExecutionStackException>(exception.InnerException);
    }

    // The first read happens with too little stack left for the parser, which stops the library halfway with .NET's own
    // exception. The probe makes sure that enough is left to get that far. The stack is small because filling Linux's
    // default stack takes longer than ExpressionTimeout. With a full stack, the library loads.
    [Fact]
    public void Evaluate_LibraryRunsOutOfStack_NextReadFailsAgain()
    {
        const string source =
            "exports.a = 1; eval('['.repeat(200) + ']'.repeat(200)); exports.b = 2;";
        const string expression =
            """
            const probe = depth => depth === 0 ? 0 : probe(depth - 1) + 1;
            const read = () => {
                probe(20);
                try { return typeof shop.b; } catch (error) { return error.message.includes('shop'); }
            };
            const reads = [];
            const a = () => { try { b(); } catch (error) { reads.push(read()); throw error; } };
            const b = () => c();
            const c = () => a();
            try { a(); } catch { }
            [reads[0], read()]
            """;
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxRecursionDepth = 100_000,
            MemoryLimitBytes = TestEvaluator.MuchMemory,
            ConfigureEngine = CatchClrExceptions,
        };

        string? reads = null;
        Exception? unexpected = RunWithStack(
            512 * 1024,
            () => reads = Evaluate(expression, WithLibrary(source), options));

        Assert.Null(unexpected);
        Assert.Equal("[false,true]", reads);
        Assert.Equal("\"number\"", Evaluate("typeof shop.b", WithLibrary(source), options));
    }

    // The last two sources spend the time in one regular expression, and in the getter that gives the error's name.
    [Theory]
    [InlineData("while (true) {}")]
    [InlineData("/(a+)+$/.test('a'.repeat(40) + '!');")]
    [InlineData("var e = new Error(); Object.defineProperty(e, 'name', { get() { for (;;) {} } }); throw e;")]
    public void Evaluate_LibraryLoadsPastExpressionTimeout_ThrowsTimeout(string source)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(200),
            MaxStatements = TestEvaluator.ManyStatements,
            ConfigureEngine = CatchClrExceptions,
        };

        AssertLoadingFailsWith<TimeoutException>(source, options);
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
            MemoryLimitBytes = 4L * 1024 * 1024,
            ConfigureEngine = CatchClrExceptions,
        };

        AssertLoadingFailsWith<MemoryLimitExceededException>(
            "var a = []; for (;;) a.push('x'.repeat(1000));",
            options);
    }

    [Fact]
    public void Evaluate_LibraryRecursesTooDeeplyWhileLoading_ThrowsRangeError()
    {
        AssertLoadingFailsWith<JavaScriptErrorException>(
            "(function f() { return f() + 1; })();",
            WithCatchClrExceptions(),
            error => Assert.Equal("RangeError", error.ErrorName));
    }

    // The loop before the read, the library and the loop after it are each within the limit, but not together.
    [Theory]
    [InlineData("LOOP; shop.a; LOOP; 1")]
    [InlineData("Promise.resolve().then(() => { LOOP; shop.a; LOOP; return 1; })")]
    [InlineData("({ toJSON() { LOOP; shop.a; LOOP; return 1; } })")]
    public void Evaluate_LoadingLibrary_DoesNotStartTheStatementLimitAgain(string template)
    {
        const string loop = "for (let i = 0; i < 300; i++) { i; }";
        ExpressionContext context = WithLibrary(loop + " exports.a = 1;");
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxStatements = 750,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + template.Replace("LOOP", loop, StringComparison.Ordinal) + " }}",
            options,
            context);

        Assert.IsType<StatementsCountOverflowException>(exception.InnerException);
        Assert.Equal("1", Evaluate("shop.a", context, options));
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
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
        using CancellationTokenSource caller = new(TimeSpan.FromMilliseconds(200));
        Stopwatch stopwatch = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString(
                "${{ try { shop; } catch { 'caught'; } }}",
                WithLibrary("while (true) {}"),
                caller.Token));

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10), $"Took {stopwatch.Elapsed}.");
    }

    [Theory]
    [InlineData("Object.defineProperty = Reflect.ownKeys = Reflect.apply = null")]
    [InlineData("Function.prototype.call = Function.prototype.apply = null")]
    [InlineData("Object.prototype.get = Object.prototype.value = 1")]
    [InlineData("Object.defineProperty(Object.prototype, 'exports', { set() {}, get() { return 0; } })")]
    [InlineData("Array.prototype[Symbol.iterator] = null")]
    [InlineData("Object = Reflect = Function = Error = undefined")]
    public void Evaluate_ExpressionReplacesBuiltIns_LibraryStillLoadsAndCanBeReplaced(string replacement)
    {
        ExpressionContext context = WithLibrary("exports.value = 1;")
            .WithLibrary("other", ExpressionLibrary.FromText("exports.value = 2;"));

        Assert.Equal("6", Evaluate(replacement + "; shop.value + other.value + (other = 3)", context));
    }

    // Lodash gets the global object this way.
    [Fact]
    public void Evaluate_LibraryCompilesTextToGetTheGlobalObject_NeedsTheDefaultEngineOptions()
    {
        ExpressionContext context = WithLibrary(
            "var root = Function('return this')(); exports.hasMath = root.Math === Math;");
        Action<Options>[] changes =
        [
            engineOptions => engineOptions.Host.StringCompilationAllowed = false,
            engineOptions => engineOptions.Strict(),
        ];

        Assert.Equal("true", Evaluate("shop.hasMath", context));
        Assert.All(changes, change =>
        {
            JavaScriptExpressionLanguageOptions options = new()
            {
                ConfigureEngine = change,
            };

            JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
                "${{ shop.hasMath }}",
                options,
                context);

            ArgumentException failure = Assert.IsType<ArgumentException>(exception.InnerException);
            Assert.Equal("The context library 'shop' cannot be given to JavaScript.", failure.Message);
        });
    }

    [Fact]
    public void Evaluate_LibraryNamedLikeABuiltIn_OtherLibrariesStillWork()
    {
        ExpressionContext context = WithLibrary("exports.value = 1;")
            .WithLibrary("Object", ExpressionLibrary.FromText("exports.value = 2;"))
            .WithLibrary("JSON", ExpressionLibrary.FromText("exports.value = 3;"));

        Assert.Equal("[1,2,3]", Evaluate("[shop.value, Object.value, JSON.value]", context));
    }

    [Fact]
    public void Evaluate_ExpressionReadsThePropertyDescriptor_FindsOnlyAGetterAndSetter()
    {
        const string expression =
            """
            const property = Object.getOwnPropertyDescriptor(globalThis, 'shop');
            property.set();
            [
                typeof shop,
                property.enumerable,
                property.get.call(null).value,
                Reflect.ownKeys(property.get).join(),
                typeof module,
                typeof exports,
                typeof require
            ]
            """;

        Assert.Equal(
            """["undefined",false,1,"length,name","undefined","undefined","undefined"]""",
            Evaluate(expression, WithLibrary("exports.value = 1;")));
    }

    [Theory]
    [InlineData("undefined")]
    [InlineData("__proto__")]
    [InlineData("class")]
    public void Evaluate_LibraryNameReservedInJavaScript_ThrowsNamingTheLibrary(string name)
    {
        ExpressionContext context = new ExpressionContext()
            .WithLibrary(name, ExpressionLibrary.FromText("exports.value = 1;"));

        Assert.Equal(
            $"The context name '{name}' is reserved in JavaScript. Give the library another name.",
            EvaluateExpectingArgumentException("1", context).Message);
    }

    // Not inlined, so no local variable of the test keeps the library alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference EvaluateWithNewLibrary()
    {
        ExpressionLibrary library = ExpressionLibrary.FromText("exports.value = 1;");
        Evaluate("shop.value", new ExpressionContext().WithLibrary("shop", library));

        return new WeakReference(library);
    }

    private static ExpressionContext WithLibrary(string source)
    {
        return new ExpressionContext().WithLibrary("shop", ExpressionLibrary.FromText(source));
    }

    private static ExpressionContext WithTwoNames(string source)
    {
        ExpressionLibrary library = ExpressionLibrary.FromText(source);

        return new ExpressionContext()
            .WithLibrary("first", library)
            .WithLibrary("second", library);
    }

    private static string Evaluate(
        string expression,
        ExpressionContext context,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        return TestEvaluator.EvaluateString("${{ " + expression + " }}", options, context)?.ToJsonString() ?? "null";
    }

    private static ArgumentException EvaluateExpectingArgumentException(string expression, ExpressionContext context)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            context: context);

        return Assert.IsType<ArgumentException>(exception.InnerException);
    }

    private static void AssertJavaScriptError(string? expectedErrorName, ArgumentException failure)
    {
        JavaScriptErrorException javaScriptError = Assert.IsType<JavaScriptErrorException>(failure.InnerException);
        Assert.Equal(expectedErrorName, javaScriptError.ErrorName);
    }

    // Also for expressions that try to catch the failure.
    private static void AssertLoadingFailsWith<TInnerException>(
        string source,
        JavaScriptExpressionLanguageOptions options,
        Action<TInnerException>? inspect = null)
        where TInnerException : Exception
    {
        Assert.All(_catchingExpressions, expression =>
        {
            JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
                "${{ " + expression + " }}",
                options,
                WithLibrary(source));

            TInnerException failure = Assert.IsType<TInnerException>(exception.InnerException);
            inspect?.Invoke(failure);
        });
    }

    private static long MeasureAllocation(Action action)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        action();

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static Exception? RunWithStack(int stackSize, Action action)
    {
        Exception? exception = null;
        Thread thread = new(() => exception = Record.Exception(action), stackSize);
        thread.Start();
        thread.Join();

        return exception;
    }

    private static JavaScriptExpressionLanguageOptions WithCatchClrExceptions()
    {
        return new JavaScriptExpressionLanguageOptions
        {
            ConfigureEngine = CatchClrExceptions,
        };
    }

    // Lets expressions catch every .NET exception that Jint allows them to.
    private static void CatchClrExceptions(Options engineOptions)
    {
        engineOptions.CatchClrExceptions();
    }
}
