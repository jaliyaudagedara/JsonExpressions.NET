using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Acornima;
using Jint;
using Jint.Runtime;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// What the builder of JavaScript does in its own way.
/// </summary>
public sealed class LanguageBuilderTests
{
    // Says each time that it runs, through the function that ConfigureEngine gives the engine.
    private const string CountedLibrary = "loaded(); exports.value = 1;";

    private const string EndlessLoop = "while (true) {}";

    private const string SlowMatch = "/(a+)+$/.test('a'.repeat(40)+'!')";

    private static string Twice => JavaScriptTexts.Facts.Twice;

    [Fact]
    public void Constructor_NullOptionsOrLanguage_ThrowsArgumentNullException()
    {
        Assert.Equal(
            "options",
            Assert.Throws<ArgumentNullException>(
                () => new JavaScriptExpressionLanguageBuilder((JavaScriptExpressionLanguageOptions)null!)).ParamName);
        Assert.Equal(
            "language",
            Assert.Throws<ArgumentNullException>(
                () => new JavaScriptExpressionLanguageBuilder((JavaScriptExpressionLanguage)null!)).ParamName);
    }

    // A language has a constructor that fits new() too, so C# must be told which of the two is meant.
    [Fact]
    public void Constructor_OptionsWrittenWithoutTheirType_AreTheOptionsOfTheLanguage()
    {
        JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder(new()
        {
            MaxResultLength = 5,
        })
            .AddFunctions("text", "() => '0123456789'")
            .Build();

        Assert.Throws<JsonExpressionException>(() => Evaluate(language, "text()"));
        Assert.Equal("\"012\"", Evaluate(language, "text().substring(0, 3)"));
    }

    // The options are read by the constructor, with the exceptions of the language's constructor.
    [Fact]
    public void Constructor_OptionsThatJavaScriptCannotUse_ThrowsAsTheLanguageDoes()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxResultLength = 0,
        };

        Assert.Equal(
            Assert.Throws<ArgumentOutOfRangeException>(() => new JavaScriptExpressionLanguage(options)).Message,
            Assert.Throws<ArgumentOutOfRangeException>(() => new JavaScriptExpressionLanguageBuilder(options)).Message);
    }

    [Fact]
    public void Build_FunctionOfTheBaseLanguage_IsNotParsedAgain()
    {
        JavaScriptExpressionLanguage baseLanguage = BuildLanguage("double", Twice.PadRight(TestEvaluator.LongTextLength));
        WithAnswer(baseLanguage);
        JavaScriptExpressionLanguage? language = null;

        long allocated = TestEvaluator.MeasureAllocation(() => language = WithAnswer(baseLanguage));

        Assert.Equal("84", Evaluate(language!, "double(answer())"));
        Assert.True(allocated < TestEvaluator.LongTextLength, $"Allocated {allocated} bytes.");
    }

    [Fact]
    public void Build_SeveralFunctionsAndLibraries_ConfiguresOneEngineForThemAll()
    {
        int calls = 0;
        JavaScriptExpressionLanguage baseLanguage = BuildLanguage("twice", Twice, _ => Interlocked.Increment(ref calls));

        JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder(baseLanguage)
            .AddFunctions("answer", "() => 42")
            .AddLibraries("shop", JavaScriptLibrary.FromText("exports.value = 1;"))
            .AddFunctions("half", "value => value / 2")
            .AddLibraries("mint", JavaScriptLibrary.FromText("exports.value = shop.value + 1;"))
            .Build();

        Assert.NotSame(baseLanguage, language);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Build_NothingAdded_GivesTheLanguageAndConfiguresNoEngine()
    {
        int calls = 0;
        JavaScriptExpressionLanguage baseLanguage = BuildLanguage("twice", Twice, _ => Interlocked.Increment(ref calls));

        Assert.Same(baseLanguage, new JavaScriptExpressionLanguageBuilder(baseLanguage).Build());
        Assert.Equal("42", Evaluate(baseLanguage, "twice(21)"));
        Assert.Equal(2, calls);
    }

    // The base language ran its library when it was created. A new language runs only what is new.
    [Fact]
    public void Build_LibraryOfTheBaseLanguage_IsNotRunAgain()
    {
        int loads = 0;
        JavaScriptExpressionLanguage baseLanguage = CreateWithCountedLibrary(() => loads++);

        JavaScriptExpressionLanguage language = WithShop(WithAnswer(baseLanguage), "exports.value = 2;");

        Assert.Equal(1, loads);
        Assert.Equal("3", Evaluate(language, "counted.value + shop.value"));
        Assert.Equal(2, loads);
    }

    [Fact]
    public void Build_NewLibraryReadsALibraryOfTheBaseLanguageWhileItLoads_Works()
    {
        int loads = 0;
        JavaScriptExpressionLanguage baseLanguage = CreateWithCountedLibrary(() => loads++);

        JavaScriptExpressionLanguage language = WithShop(baseLanguage, "exports.value = counted.value + 1;");

        Assert.Equal(2, loads);
        Assert.Equal("2", Evaluate(language, "shop.value"));
    }

    [Fact]
    public void Build_NewLibraryCallsAFunctionOfTheBaseLanguageWhileItLoads_Works()
    {
        JavaScriptExpressionLanguage baseLanguage = BuildLanguage("twice", Twice);

        JavaScriptExpressionLanguage language = WithShop(baseLanguage, "exports.value = twice(21);");

        Assert.Equal("42", Evaluate(language, "shop.value"));
    }

    [Fact]
    public void Build_NewLanguageNoLongerUsed_IsReleasedWhileTheBaseLanguageLives()
    {
        JavaScriptExpressionLanguage baseLanguage = BuildLanguage("twice", Twice);
        WeakReference language = EvaluateWithNewLanguage(baseLanguage);

        Assert.Equal(0, GarbageCollection.CountAlive(language));
        Assert.Equal("42", Evaluate(baseLanguage, "twice(21)"));
    }

    [Fact]
    public void Build_TwoBrokenLibraries_ThrowsForTheFirstInNameOrder()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("second", JavaScriptLibrary.FromText("throw new Error();"))
            .WithLibraries("first", JavaScriptLibrary.FromText("throw new Error();"))
            .WithLibraries("third", JavaScriptLibrary.FromText("throw new Error();"));

        TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "first");
    }

    // The library that is read fails, so it is the one that is named, not the one that reads it.
    [Fact]
    public void Build_LibraryReadsABrokenLibraryWhileLoading_ThrowsForTheBrokenOne()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("first", JavaScriptLibrary.FromText("exports.value = second.value;"))
            .WithLibraries("second", JavaScriptLibrary.FromText("throw new Error();"));

        TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "second");
    }

    [Fact]
    public void Build_ConfigureEngineThrows_PassesTheExceptionOnUnchanged()
    {
        FormatException expected = new("Not configured.");
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = _ => throw expected,
        };
        TestCode testCode = new TestCode()
            .WithFunctions("twice", Twice);

        FormatException exception = Assert.Throws<FormatException>(() => testCode.BuildLanguage(options));

        Assert.Same(expected, exception);
    }

    // The language parses function text as the engine that ConfigureEngine sets up parses it.
    [Fact]
    public void Build_StrictEngine_RefusesFunctionTextThatOnlySloppyModeAllows()
    {
        const string text = "function (value, value) { return value; }";
        TestCode testCode = new TestCode()
            .WithFunctions("last", text);
        JavaScriptExpressionLanguageOptions strict = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Strict(),
        };

        Exception cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "last", strict);

        Assert.EndsWith(
            " (1:18)",
            Assert.IsType<SyntaxErrorException>(cause).Message,
            StringComparison.Ordinal);
        Assert.Equal("2", TestEvaluator.EvaluateString("${{ last(1, 2) }}", testCode.BuildLanguage())?.ToJsonString());
    }

    [Theory]
    [InlineData(SharedFacts.FunctionKind, "(() => { " + EndlessLoop + " })()")]
    [InlineData(SharedFacts.LibraryKind, EndlessLoop)]
    public void Build_CodeNeverEnds_ThrowsNamingItAtTheTimeLimit(string kind, string text)
    {
        JavaScriptExpressionLanguageOptions options = WithoutOtherLimits(TimeSpan.FromMilliseconds(100));

        InvalidOperationException failure = BuildExpectingTimeLimit(
            TestCode.Create(kind, "work", text),
            options,
            TimeSpan.FromMilliseconds(300));

        Assert.Equal($"JavaScript cannot use the {kind} 'work'.", failure.Message);
    }

    // The time limit is the expression timeout when that is the longer one.
    [Fact]
    public void Build_ExpressionTimeoutLongerThanTheShortestCodeCheckTimeout_AllowsThatLong()
    {
        JavaScriptExpressionLanguageOptions options = WithoutOtherLimits(TimeSpan.FromSeconds(30));
        TestCode testCode = new TestCode()
            .WithLibraries(
                "shop",
                JavaScriptLibrary.FromText(TestEvaluator.LibraryThatLoadsFor300Milliseconds));

        JavaScriptExpressionLanguage language = testCode.BuildLanguage(
            new JavaScriptExpressionLanguage(options, TimeSpan.FromMilliseconds(50)));

        Assert.Equal("1", Evaluate(language, "shop.value"));
    }

    // The memory limit is the one of an expression when that is the higher one.
    [Fact]
    public void Build_MaxMemoryBytesHigherThanTheLowestCodeCheckLimit_AllowsThatMuch()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxMemoryBytes = 1024L * 1024 * 1024,
        };
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText(TestEvaluator.CreateLibraryThatAllocates(320)));

        Assert.Equal("1", Evaluate(testCode.BuildLanguage(options), "1"));
    }

    // One regular expression match is not stopped by the time limit, so it keeps the expression timeout.
    [Theory]
    [InlineData(SharedFacts.FunctionKind, SlowMatch)]
    [InlineData(SharedFacts.FunctionKind, SlowMatch + " ? 1 : () => 1")]
    [InlineData(SharedFacts.LibraryKind, "exports.isMatch = " + SlowMatch + ";")]
    public void Build_RegularExpressionNeverEnds_StopsAtExpressionTimeout(string kind, string text)
    {
        TimeSpan expressionTimeout = TimeSpan.FromMilliseconds(200);
        JavaScriptExpressionLanguageOptions options = WithoutOtherLimits(expressionTimeout);

        Exception cause = TestEvaluator.BuildExpectingRefused(
            TestCode.Create(kind, "work", text),
            kind,
            "work",
            options);

        RegexMatchTimeoutException timeout = Assert.IsType<RegexMatchTimeoutException>(cause);
        Assert.Equal(expressionTimeout, timeout.MatchTimeout);
    }

    [Theory]
    [InlineData(SharedFacts.FunctionKind, "(() => { " + EndlessLoop + " })()")]
    [InlineData(SharedFacts.LibraryKind, EndlessLoop)]
    public void Build_CodeRunsTooManyStatements_ThrowsNamingIt(string kind, string text)
    {
        TestCode testCode = TestCode.Create(kind, "work", text);

        Assert.IsType<StatementsCountOverflowException>(
            TestEvaluator.BuildExpectingRefused(testCode, kind, "work"));
    }

    // Loading one of these takes over 100 statements, so three together are well past the limit.
    [Fact]
    public void Build_SeveralLibrariesEachWithinStatementLimit_Succeeds()
    {
        const string text = "for (let i = 0; i < 100; i++) { i; } exports.value = 1;";
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxStatements = 250,
        };
        TestCode testCode = new TestCode()
            .WithLibraries("first", JavaScriptLibrary.FromText(text))
            .WithLibraries("second", JavaScriptLibrary.FromText(text))
            .WithLibraries("third", JavaScriptLibrary.FromText(text));

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ first.value + second.value }}",
            testCode.BuildLanguage(options));

        Assert.Equal("2", result?.ToJsonString());
    }

    [Fact]
    public void Build_LibraryAllocatesTooMuch_ThrowsNamingTheLibrary()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxStatements = TestEvaluator.ManyStatements,
            MaxMemoryBytes = 4L * 1024 * 1024,
        };
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText("var a = []; for (;;) a.push('x'.repeat(1000));"));

        Exception cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "shop", options);
        Assert.IsType<MemoryLimitExceededException>(cause);
    }

    [Fact]
    public void Build_LibraryRecursesTooDeeply_ThrowsNamingTheLibrary()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText("(function f() { return f() + 1; })();"));

        Exception cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "shop");
        Assert.IsType<RecursionDepthOverflowException>(cause);
    }

    private static WeakReference EvaluateWithNewLanguage(JavaScriptExpressionLanguage baseLanguage)
    {
        JavaScriptExpressionLanguage language = WithAnswer(baseLanguage);

        Assert.Equal("84", Evaluate(language, "twice(answer())"));

        return new WeakReference(language);
    }

    private static JavaScriptExpressionLanguage BuildLanguage(
        string functionName,
        string functionText,
        Action<Options>? configureEngine = null)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = configureEngine,
        };

        return new TestCode()
            .WithFunctions(functionName, functionText)
            .BuildLanguage(options);
    }

    private static JavaScriptExpressionLanguage CreateWithCountedLibrary(Action loaded)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Configure(engine => engine.SetValue("loaded", loaded)),
        };

        return new TestCode()
            .WithLibraries("counted", JavaScriptLibrary.FromText(CountedLibrary))
            .BuildLanguage(options);
    }

    private static JavaScriptExpressionLanguage WithAnswer(JavaScriptExpressionLanguage language)
    {
        return new JavaScriptExpressionLanguageBuilder(language)
            .AddFunctions("answer", "() => 42")
            .Build();
    }

    private static JavaScriptExpressionLanguage WithShop(JavaScriptExpressionLanguage language, string text)
    {
        return new JavaScriptExpressionLanguageBuilder(language)
            .AddLibraries("shop", JavaScriptLibrary.FromText(text))
            .Build();
    }

    private static string Evaluate(JavaScriptExpressionLanguage language, string expression)
    {
        JsonNode? result = new JsonExpressionEvaluator(language).EvaluateString(
            "${{ " + expression + " }}",
            new ExpressionContext(),
            TestContext.Current.CancellationToken);

        return result?.ToJsonString() ?? "null";
    }

    // So that only time can end a busy loop.
    private static JavaScriptExpressionLanguageOptions WithoutOtherLimits(TimeSpan expressionTimeout)
    {
        return new JavaScriptExpressionLanguageOptions
        {
            ExpressionTimeout = expressionTimeout,
            MaxStatements = TestEvaluator.ManyStatements,
            MaxMemoryBytes = TestEvaluator.MuchMemory,
        };
    }

    private static InvalidOperationException BuildExpectingTimeLimit(
        TestCode testCode,
        JavaScriptExpressionLanguageOptions options,
        TimeSpan shortestCodeCheckTimeout)
    {
        JavaScriptExpressionLanguage language = new(options, shortestCodeCheckTimeout);

        return TestEvaluator.BuildExpectingTimeLimit(() => testCode.BuildLanguage(language), shortestCodeCheckTimeout);
    }
}
