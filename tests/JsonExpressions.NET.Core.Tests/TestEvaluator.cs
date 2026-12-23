using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

internal static class TestEvaluator
{
    public static JsonNode? EvaluateNode(JsonNode? node, FakeLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateNode(node, new ExpressionContext(), TestContext.Current.CancellationToken);
    }

    public static JsonNode? EvaluateString(string value, FakeLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.EvaluateString(value, new ExpressionContext(), TestContext.Current.CancellationToken);
    }
}
