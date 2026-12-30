using System.Diagnostics;
using System.Text.Json.Nodes;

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

    public static JsonNode? EvaluateString(
        string value,
        JavaScriptExpressionLanguageOptions? options = null,
        ExpressionContext? context = null)
    {
        return EvaluateString(value, new JavaScriptExpressionLanguage(options), context);
    }

    public static JsonNode? EvaluateString(
        string value,
        JavaScriptExpressionLanguage language,
        ExpressionContext? context = null)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateString(
            value,
            context ?? new ExpressionContext(),
            TestContext.Current.CancellationToken);
    }

    public static JsonNode? EvaluateJson(
        string json,
        ExpressionContext context,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        return EvaluateJson(json, context, new JavaScriptExpressionLanguage(options));
    }

    public static JsonNode? EvaluateJson(string json, ExpressionContext context, JavaScriptExpressionLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateJson(json, context, TestContext.Current.CancellationToken);
    }

    public static JsonExpressionException EvaluateExpectingFailure(
        string value,
        JavaScriptExpressionLanguageOptions? options = null,
        ExpressionContext? context = null)
    {
        return Assert.Throws<JsonExpressionException>(() => EvaluateString(value, options, context));
    }

    public static JsonExpressionException EvaluateExpectingFailure(
        string value,
        JavaScriptExpressionLanguage language,
        ExpressionContext? context = null)
    {
        return Assert.Throws<JsonExpressionException>(() => EvaluateString(value, language, context));
    }

    public static ExpressionContext WithJson(string name, string json)
    {
        return new ExpressionContext().WithJson(name, json);
    }

    /// <summary>
    /// Gives the message of the exception for a function that JavaScript cannot use.
    /// </summary>
    public static string RefusedFunction(string name)
    {
        return $"JavaScript cannot use the function '{name}'.";
    }

    /// <summary>
    /// Gives the message of the exception for a library that JavaScript cannot use.
    /// </summary>
    public static string RefusedLibrary(string name)
    {
        return $"JavaScript cannot use the library '{name}'.";
    }

    /// <summary>
    /// Builds a language with a function that JavaScript cannot use, and gives the cause.
    /// </summary>
    public static Exception BuildExpectingRefusedFunction(
        TestCode code,
        string name,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        InvalidOperationException exception = BuildExpectingFailure(code, options);

        Assert.Equal(RefusedFunction(name), exception.Message);

        return exception.InnerException!;
    }

    /// <summary>
    /// Builds a language with a library that JavaScript cannot use, and gives the cause.
    /// </summary>
    public static Exception BuildExpectingRefusedLibrary(
        TestCode code,
        string name,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        InvalidOperationException exception = BuildExpectingFailure(code, options);

        Assert.Equal(RefusedLibrary(name), exception.Message);

        return exception.InnerException!;
    }

    /// <summary>
    /// Builds a language whose functions or libraries JavaScript cannot use, and gives the exception, which always has
    /// the cause as its inner exception.
    /// </summary>
    public static InvalidOperationException BuildExpectingFailure(
        TestCode code,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => code.BuildLanguage(options));

        Assert.NotNull(exception.InnerException);

        return exception;
    }

    // The check of new code has a time limit that is never shorter than shortestTimeLimit, whatever the expression
    // timeout is. So it ends after that time, and long before the limit that an app gets.
    public static InvalidOperationException BuildExpectingTimeLimit(Func<object> create, TimeSpan shortestTimeLimit)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(create);

        Assert.IsType<TimeoutException>(failure.InnerException);
        Assert.InRange(stopwatch.Elapsed, shortestTimeLimit, GenerousBound);

        return failure;
    }

    // The text of a function that negates its argument the given number of times. Each negation is one more level of
    // nesting.
    public static string NestedFunction(int levels)
    {
        return "value => " + new string('!', levels) + "value";
    }

    public static long MeasureAllocation(Action action)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        action();

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
