using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

internal static class TestEvaluator
{
    public static JsonNode? EvaluateNode(JsonNode? node, IExpressionLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateNode(node, new ExpressionContext(), TestContext.Current.CancellationToken);
    }

    public static JsonNode? EvaluateJson(string json, IExpressionLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateJson(json, new ExpressionContext(), TestContext.Current.CancellationToken);
    }

    public static JsonNode? EvaluateString(string value, IExpressionLanguage language)
    {
        return EvaluateString(value, new JsonExpressionEvaluator(language));
    }

    public static JsonNode? EvaluateString(string value, JsonExpressionEvaluator evaluator)
    {
        return evaluator.EvaluateString(value, new ExpressionContext(), TestContext.Current.CancellationToken);
    }

    // In the text of a test, <br> stands for a line feed.
    public static string WithLineBreaks(string text)
    {
        return text.Replace("<br>", "\n", StringComparison.Ordinal);
    }
}
