using System.Text.Json.Nodes;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class PromiseTests
{
    [Theory]
    [InlineData("${{ Promise.resolve(42) }}", "42")]
    [InlineData("${{ (async () => 7)() }}", "7")]
    public void Evaluate_FulfilledPromise_ReturnsItsValue(string value, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value);

        Assert.Equal(expectedJson, result?.ToJsonString());
    }
}
