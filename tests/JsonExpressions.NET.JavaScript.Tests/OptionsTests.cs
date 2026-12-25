using System.Globalization;
using System.Text.Json.Nodes;
using Jint;
using Jint.Native.Temporal;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class OptionsTests
{
    [Theory]
    [InlineData(0, 1, 1, 1, 1)]
    [InlineData(-1, 1, 1, 1, 1)]
    [InlineData(1000, 0, 1, 1, 1)]
    [InlineData(1000, 1, 0, 1, 1)]
    [InlineData(1000, 1, 1, 0, 1)]
    [InlineData(1000, 1, 1, 1, 0)]
    [InlineData(1000, -1, -1, -1, -1)]
    public void Constructor_NonPositiveLimit_Throws(
        int expressionTimeoutMilliseconds,
        int maxStatements,
        long memoryLimitBytes,
        int maxRecursionDepth,
        int maxResultLength)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(expressionTimeoutMilliseconds),
            MaxStatements = maxStatements,
            MemoryLimitBytes = memoryLimitBytes,
            MaxRecursionDepth = maxRecursionDepth,
            MaxResultLength = maxResultLength,
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => new JavaScriptExpressionLanguage(options));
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
    public void Constructor_ExpressionTimeoutAboveRegexMaximum_Throws(long ticks)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromTicks(ticks),
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => new JavaScriptExpressionLanguage(options));
    }

    [Fact]
    public void Constructor_NullOptions_UsesDefaults()
    {
        JavaScriptExpressionLanguage language = new(null);

        Assert.Equal("JavaScript", language.Name);
    }

    [Fact]
    public void Options_Defaults_AreDocumentedValues()
    {
        JavaScriptExpressionLanguageOptions options = new();

        Assert.Equal(TimeSpan.FromSeconds(2), options.ExpressionTimeout);
        Assert.Equal(100_000, options.MaxStatements);
        Assert.Equal(32L * 1024 * 1024, options.MemoryLimitBytes);
        Assert.Equal(256, options.MaxRecursionDepth);
        Assert.Equal(4 * 1024 * 1024, options.MaxResultLength);
        Assert.Null(options.ConfigureEngine);
    }

    [Fact]
    public void Evaluate_BusyLoopLongerThanExpressionTimeout_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(100),
            MaxStatements = TestEvaluator.ManyStatements,
            MemoryLimitBytes = TestEvaluator.MuchMemory,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            TestEvaluator.BusyLoopFor300Milliseconds,
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsLongerTimeout_ExpressionTimeoutStillApplies()
    {
        AssertBusyLoopTimesOut(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsShorterTimeout_ShorterTimeoutApplies()
    {
        AssertBusyLoopTimesOut(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public void Evaluate_CSharpFunctionNotCalled_Throws()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ formatSku }}",
            WithCSharpFunction("formatSku", FormatSku));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_CSharpFunctionCalled_GivesItsResult()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ formatSku('PEN-01') }}",
            WithCSharpFunction("formatSku", FormatSku));

        Assert.Equal("PEN01", result?.GetValue<string>());
    }

    [Theory]
    [InlineData("${{ addOne(2.7) }}", "4")]
    [InlineData("${{ addOne() }}", "1")]
    public void Evaluate_CSharpFunctionTakesInt_ArgumentIsConvertedSilently(string template, string expected)
    {
        Func<int, int> addOne = value => value + 1;

        JsonNode? result = TestEvaluator.EvaluateString(template, WithCSharpFunction("addOne", addOne));

        Assert.Equal(expected, result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_CSharpFunctionThrows_ExceptionIsPassedOnUnchanged()
    {
        FormatException expected = new("Not a SKU.");
        Func<string, string> formatSku = _ => throw expected;

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ formatSku('PEN-01') }}",
            WithCSharpFunction("formatSku", formatSku));

        Assert.Same(expected, exception.InnerException);
    }

    [Fact]
    public void Evaluate_ContextFunctionNamedLikeCSharpFunction_ReplacesIt()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ formatSku('PEN-01') }}",
            WithCSharpFunction("formatSku", FormatSku),
            new ExpressionContext().WithFunction("formatSku", "sku => 'context'"));

        Assert.Equal("context", result?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_ContextDataNamedLikeCSharpFunction_ReplacesIt()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ formatSku }}",
            WithCSharpFunction("formatSku", FormatSku),
            new ExpressionContext().WithData("formatSku", "context"));

        Assert.Equal("context", result?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_ContextLibraryNamedLikeCSharpFunction_ReplacesIt()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ formatSku('PEN-01') }}",
            WithCSharpFunction("formatSku", FormatSku),
            new ExpressionContext().WithLibrary(
                "formatSku",
                ExpressionLibrary.FromText("module.exports = sku => 'context';")));

        Assert.Equal("context", result?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_DefaultTimeZone_IsUtc()
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ new Date(2026, 0, 2).toISOString() }}");

        Assert.Equal("2026-01-02T00:00:00.000Z", result?.GetValue<string>());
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

    [Fact]
    public void Evaluate_DefaultTemporalTimeZone_IsUtc()
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ Temporal.Now.timeZoneId() }}");

        Assert.Equal("UTC", result?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsTemporalTimeZoneProvider_ReplacesUtc()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Temporal.TimeZoneProvider = DefaultTimeZoneProvider.Instance,
        };

        JsonNode? result = TestEvaluator.EvaluateString("${{ Temporal.Now.timeZoneId() }}", options);

        Assert.Equal(DefaultTimeZoneProvider.Instance.GetDefaultTimeZone(), result?.GetValue<string>());
    }

    // Jint's Intl.DateTimeFormat uses the host's time zone, not the engine's, unless the expression names one.
    [Fact]
    public void Evaluate_IntlDateTimeFormatGivenUtc_FormatsInUtc()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ new Intl.DateTimeFormat('en-US', { timeStyle: 'short', timeZone: 'UTC' })"
            + ".format(new Date(Date.UTC(2026,0,2,13,4,5))) }}");

        Assert.Equal("1:04 PM", result?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_DefaultCulture_IsInvariant()
    {
        // Day and month order and the AM/PM casing differ from common host cultures such as en-NZ and en-GB.
        JsonNode? result = TestEvaluator.EvaluateString("${{ new Date(Date.UTC(2026,0,2,13,4,5)).toLocaleString() }}");

        Assert.Equal("1/2/2026, 1:04:05 PM", result?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsCulture_ReplacesInvariant()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Culture = CultureInfo.GetCultureInfo("de-DE"),
        };

        JsonNode? result = TestEvaluator.EvaluateString("${{ (1234.5).toLocaleString() }}", options);

        Assert.Equal("1.234,5", result?.GetValue<string>());
    }

    private static void AssertBusyLoopTimesOut(TimeSpan expressionTimeout, TimeSpan engineTimeout)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = expressionTimeout,
            MaxStatements = TestEvaluator.ManyStatements,
            MemoryLimitBytes = TestEvaluator.MuchMemory,
            ConfigureEngine = engineOptions => engineOptions.TimeoutInterval(engineTimeout),
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            TestEvaluator.BusyLoopFor300Milliseconds,
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    private static string FormatSku(string sku)
    {
        return sku.Replace("-", "", StringComparison.Ordinal);
    }

    private static JavaScriptExpressionLanguageOptions WithCSharpFunction(string name, Delegate function)
    {
        return new JavaScriptExpressionLanguageOptions
        {
            ConfigureEngine = engineOptions => engineOptions.Configure(engine => engine.SetValue(name, function)),
        };
    }
}
