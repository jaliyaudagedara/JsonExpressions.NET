using System.Diagnostics;
using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

internal static class TestEvaluator
{
    // High enough that a timeout, not the statement count, ends a busy loop.
    public const int ManyStatements = 1_000_000_000;

    // High enough that a timeout, not the memory limit, ends a busy loop that allocates, as Date.now() does.
    public const long MuchMemory = long.MaxValue / 2;

    // Long enough that parsing it allocates far more than anything else in an evaluation.
    public const int LongTextLength = 1_000_000;

    // Far longer than a time limit of a test, and far shorter than a time limit that was not applied.
    public static readonly TimeSpan GenerousBound = TimeSpan.FromSeconds(20);

    // Enough for text that is nested deeper than Jint allows, so that Jint refuses it and not the thread.
    public const int LargeStack = 64 * 1024 * 1024;

    // The most levels of NestedFunction that Jint allows, in the text of a function, of a library and of an expression.
    public const int DeepestNesting = 256;

    public const string BusyLoopFor300Milliseconds =
        "${{ var start = Date.now(); while (Date.now() - start < 300) {} 1 }}";

    public const string LibraryThatLoadsFor300Milliseconds =
        "var start = Date.now(); while (Date.now() - start < 300) {} exports.value = 1;";

    public static JsonNode? EvaluateString(
        string value,
        JavaScriptExpressionLanguageOptions? options = null,
        ExpressionContext? expressionContext = null)
    {
        return EvaluateString(value, new JavaScriptExpressionLanguage(options), expressionContext);
    }

    public static JsonNode? EvaluateString(
        string value,
        JavaScriptExpressionLanguage language,
        ExpressionContext? expressionContext = null)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateString(
            value,
            expressionContext ?? new ExpressionContext(),
            TestContext.Current.CancellationToken);
    }

    public static JsonNode? EvaluateJson(
        string json,
        ExpressionContext expressionContext,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        return EvaluateJson(json, expressionContext, new JavaScriptExpressionLanguage(options));
    }

    public static JsonNode? EvaluateJson(
        string json,
        ExpressionContext expressionContext,
        JavaScriptExpressionLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateJson(json, expressionContext, TestContext.Current.CancellationToken);
    }

    public static JsonExpressionException EvaluateStringExpectingFailure(
        string value,
        JavaScriptExpressionLanguageOptions? options = null,
        ExpressionContext? expressionContext = null)
    {
        return Assert.Throws<JsonExpressionException>(() => EvaluateString(value, options, expressionContext));
    }

    public static JsonExpressionException EvaluateStringExpectingFailure(
        string value,
        JavaScriptExpressionLanguage language,
        ExpressionContext? expressionContext = null)
    {
        return Assert.Throws<JsonExpressionException>(() => EvaluateString(value, language, expressionContext));
    }

    public static ExpressionContext WithJson(string name, string json)
    {
        return new ExpressionContext()
            .WithJson(name, json);
    }

    /// <summary>
    /// Builds a language with a function or a library that JavaScript cannot use, and gives the cause.
    /// </summary>
    public static Exception BuildExpectingRefused(
        TestCode testCode,
        string kind,
        string name,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        return SharedFacts.ExpectRefused("JavaScript", kind, name, () => testCode.BuildLanguage(options));
    }

    // The check of new code has a time limit that is never shorter than shortestCodeCheckTimeout, whatever the
    // expression timeout is. So it ends after that time, and long before the limit that an app gets.
    public static InvalidOperationException BuildExpectingTimeLimit(Func<object> create, TimeSpan shortestCodeCheckTimeout)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(create);

        Assert.IsType<TimeoutException>(failure.InnerException);
        Assert.InRange(stopwatch.Elapsed, shortestCodeCheckTimeout, GenerousBound);

        return failure;
    }

    // The text of a function that negates its argument the given number of times. Each negation is one more level of
    // nesting.
    public static string NestedFunction(int levels)
    {
        return "value => " + new string('!', levels) + "value";
    }

    // The text of a library that allocates about this much while it loads, and keeps none of it.
    public static string CreateLibraryThatAllocates(int mebibytes)
    {
        return $"for (let i = 0; i < {mebibytes}; i++) 'x'.repeat(512 * 1024); exports.value = 1;";
    }

    public static long MeasureAllocation(Action action)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        action();

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
