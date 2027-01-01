using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jint;
using Jint.Constraints;
using JsonExpressions.NET.JavaScript.Engines;

namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// How the language reads its options.
/// </summary>
public sealed class LanguageOptionsTests
{
    [Theory]
    [InlineData(0, 1, 1, 1, 1, "options.ExpressionTimeout")]
    [InlineData(-1, 1, 1, 1, 1, "options.ExpressionTimeout")]
    [InlineData(1000, 0, 1, 1, 1, "options.MaxStatements")]
    [InlineData(1000, 1, 0, 1, 1, "options.MaxMemoryBytes")]
    [InlineData(1000, 1, 1, 0, 1, "options.MaxRecursionDepth")]
    [InlineData(1000, 1, 1, 1, 0, "options.MaxResultLength")]
    [InlineData(1000, -1, -1, -1, -1, "options.MaxStatements")]
    public void Constructor_NonPositiveLimit_ThrowsNamingTheOption(
        int expressionTimeoutMilliseconds,
        int maxStatements,
        long maxMemoryBytes,
        int maxRecursionDepth,
        int maxResultLength,
        string expectedParameterName)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(expressionTimeoutMilliseconds),
            MaxStatements = maxStatements,
            MaxMemoryBytes = maxMemoryBytes,
            MaxRecursionDepth = maxRecursionDepth,
            MaxResultLength = maxResultLength,
        };

        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => new JavaScriptExpressionLanguage(options));

        Assert.Equal(expectedParameterName, exception.ParamName);
    }

    [Fact]
    public void Constructor_MaximumExpressionTimeout_IsAcceptedAndSettlesPromises()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(int.MaxValue - 1L),
        };

        JsonNode? result = TestEvaluator.EvaluateString("${{ Promise.resolve(42) }}", options);

        Assert.Equal("42", result?.ToJsonString());
    }

    [Theory]
    [InlineData(int.MaxValue * TimeSpan.TicksPerMillisecond)]
    [InlineData(long.MaxValue)]
    public void Constructor_ExpressionTimeoutAboveRegexMaximum_ThrowsNamingTheOption(long ticks)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromTicks(ticks),
        };

        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => new JavaScriptExpressionLanguage(options));

        Assert.Equal("options.ExpressionTimeout", exception.ParamName);
    }

    [Fact]
    public void Options_Defaults_AreDocumentedValues()
    {
        JavaScriptExpressionLanguageOptions options = new();

        Assert.Equal(TimeSpan.FromSeconds(2), options.ExpressionTimeout);
        Assert.Equal(1_000_000, options.MaxStatements);
        Assert.Equal(32L * 1024 * 1024, options.MaxMemoryBytes);
        Assert.Equal(256, options.MaxRecursionDepth);
        Assert.Equal(4 * 1024 * 1024, options.MaxResultLength);
        Assert.Null(options.ConfigureEngine);
    }

    // Each call of the function that compares counts as a statement.
    [Fact]
    public void Evaluate_SortOf5000ItemsWithTheDefaults_Succeeds()
    {
        Random random = new(1);
        int[] prices = [.. Enumerable.Range(0, 5_000).Select(_ => random.Next())];

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ prices.sort((a, b) => a - b) }}",
            expressionContext: new ExpressionContext()
                .WithNode("prices", JsonSerializer.SerializeToNode(prices)));

        Assert.Equal(prices.Order(), result!.AsArray().Select(price => price!.GetValue<int>()));
    }

    // Each new value would fail the expression, or change its result.
    [Fact]
    public void Build_OptionsChangedLater_KeepsWhatItWasGiven()
    {
        const string expression =
            "${{ [twice(21), shop.value, isConfigured, depth(20), 'x'.repeat(50)] }}";
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Configure(engine => engine.SetValue("isConfigured", true)),
        };
        JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder(options)
            .AddFunctions("twice", JavaScriptTexts.Facts.Twice)
            .AddFunctions("depth", "function depth(count) { return count === 0 ? 0 : 1 + depth(count - 1); }")
            .AddLibraries("shop", JavaScriptLibrary.FromText("exports.value = 1;"))
            .Build();
        JsonExpressionEvaluator evaluator = new(language);

        options.ExpressionTimeout = TimeSpan.FromTicks(1);
        options.MaxStatements = 1;
        options.MaxMemoryBytes = 1;
        options.MaxRecursionDepth = 1;
        options.MaxResultLength = 1;
        options.ConfigureEngine = _ => throw new InvalidOperationException("Read after the language was created.");
        JsonNode? result = evaluator.EvaluateString(
            expression,
            new ExpressionContext(),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            $"""[42,1,true,20,"{new string('x', 50)}"]""",
            result?.ToJsonString());
    }

    [Fact]
    public void Constructor_WithoutFunctionsAndLibraries_DoesNotConfigureAnEngine()
    {
        int calls = 0;
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = _ => Interlocked.Increment(ref calls),
        };

        _ = new JavaScriptExpressionLanguage(options);

        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(100, 30_000)]
    [InlineData(30_000, 100)]
    public void Evaluate_ConfigureEngineSetsAnotherTimeout_TheShorterOneApplies(
        int expressionTimeoutMilliseconds,
        int engineTimeoutMilliseconds)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(expressionTimeoutMilliseconds),
            MaxStatements = TestEvaluator.ManyStatements,
            MaxMemoryBytes = TestEvaluator.MuchMemory,
            ConfigureEngine = engineOptions => engineOptions.TimeoutInterval(
                TimeSpan.FromMilliseconds(engineTimeoutMilliseconds)),
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            TestEvaluator.BusyLoopFor300Milliseconds,
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_DelegateFromConfigureEngineCalled_GivesItsResult()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ formatSku('PEN-01') }}",
            WithEngineDelegate("formatSku", FormatSku));

        Assert.Equal("PEN01", result?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_DelegateFromConfigureEngineThrows_ExceptionIsPassedOnUnchanged()
    {
        FormatException expected = new("Not a SKU.");
        Func<string, string> formatSku = _ => throw expected;

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ formatSku('PEN-01') }}",
            WithEngineDelegate("formatSku", formatSku));

        Assert.Same(expected, exception.InnerException);
    }

    [Fact]
    public void Evaluate_FunctionNamedLikeADelegateFromConfigureEngine_ReplacesIt()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("formatSku", "sku => 'function'");
        JavaScriptExpressionLanguage language = testCode.BuildLanguage(WithEngineDelegate("formatSku", FormatSku));

        JsonNode? result = TestEvaluator.EvaluateString("${{ formatSku('PEN-01') }}", language);

        Assert.Equal("function", result?.GetValue<string>());
    }

    // Not through an expression, because a machine can have the same time zone and culture.
    [Fact]
    public void CreateOptions_Defaults_AreUtcAndTheInvariantCulture()
    {
        EngineConfiguration engineConfiguration = new(
            new JavaScriptExpressionLanguageOptions(),
            TimeSpan.FromMinutes(1));

        Options engineOptions = engineConfiguration.CreateOptions(new OperationDeadlineConstraint());

        Assert.Same(TimeZoneInfo.Utc, engineOptions.TimeZone);
        Assert.Same(CultureInfo.InvariantCulture, engineOptions.Culture);
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsStrict_RefusesWhatOnlySloppyModeAllows()
    {
        const string value = "${{ var package = 1; package }}";
        JavaScriptExpressionLanguageOptions strict = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Strict(),
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(value, strict);

        Assert.Equal("Unexpected strict mode reserved word (<anonymous>:1:5)", exception.InnerException?.Message);
        Assert.Equal(1, TestEvaluator.EvaluateString(value)?.GetValue<int>());
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsTimeZone_ReplacesUtc()
    {
        TimeZoneInfo plusFive = TimeZoneInfo.CreateCustomTimeZone("Plus5", TimeSpan.FromHours(5), "Plus5", "Plus5");
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions => engineOptions.TimeZone = plusFive,
        };

        JsonNode? result = TestEvaluator.EvaluateString("${{ new Date(2026, 0, 2).toISOString() }}", options);

        Assert.Equal("2026-01-01T19:00:00.000Z", result?.GetValue<string>());
    }

    private static string FormatSku(string sku)
    {
        return sku.Replace("-", "", StringComparison.Ordinal);
    }

    private static JavaScriptExpressionLanguageOptions WithEngineDelegate(string name, Delegate function)
    {
        return new JavaScriptExpressionLanguageOptions
        {
            ConfigureEngine = engineOptions => engineOptions.Configure(engine => engine.SetValue(name, function)),
        };
    }
}
