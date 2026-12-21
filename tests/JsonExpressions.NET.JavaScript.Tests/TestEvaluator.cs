using System.Text.Json.Nodes;

namespace JsonExpressions.NET.JavaScript.Tests;

internal static class TestEvaluator
{
    // High enough that a timeout, not the statement count, ends a busy loop.
    public const int ManyStatements = 1_000_000_000;

    // High enough that a timeout, not the memory limit, ends a busy loop that allocates, as Date.now() does.
    public const long MuchMemory = long.MaxValue / 2;

    public const string BusyLoopFor300Milliseconds =
        "${{ var start = Date.now(); while (Date.now() - start < 300) {} 1 }}";

    public static JsonNode? Evaluate(
        string template,
        JavaScriptExpressionLanguageOptions? options = null,
        ExpressionContext? context = null)
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));

        return evaluator.Evaluate(
            JsonValue.Create(template),
            context ?? new ExpressionContext(),
            TestContext.Current.CancellationToken);
    }

    public static JsonNode? EvaluateJson(
        string json,
        ExpressionContext context,
        JavaScriptExpressionLanguageOptions? options = null)
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));

        return evaluator.EvaluateJson(json, context, TestContext.Current.CancellationToken);
    }

    public static JsonExpressionException EvaluateExpectingFailure(
        string template,
        JavaScriptExpressionLanguageOptions? options = null,
        ExpressionContext? context = null)
    {
        return Assert.Throws<JsonExpressionException>(() => Evaluate(template, options, context));
    }

    public static ExpressionContext WithData(string json)
    {
        return new ExpressionContext().WithData("data", JsonNode.Parse(json));
    }

    public static string? JavaScriptErrorName(JsonExpressionException exception)
    {
        JavaScriptErrorException javaScriptError = Assert.IsType<JavaScriptErrorException>(exception.InnerException);

        return javaScriptError.ErrorName;
    }
}
