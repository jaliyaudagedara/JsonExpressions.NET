using System.Text.Json.Nodes;
using Jint;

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

    [Fact]
    public void Evaluate_AppMethodThrowsCancellationAfterAnAwait_GivesThatException()
    {
        TaskCanceledException failure = new();
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TestEvaluator.GenerousBound,
            ConfigureEngine = engineOptions =>
            {
                engineOptions.ExperimentalFeatures = ExperimentalFeature.TaskInterop;
                engineOptions.Configure(engine => engine
                    .SetValue("later", () => Task.Delay(50))
                    .SetValue("call", int () => throw failure));
            },
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ (async () => { await later(); return call(); })() }}",
            options);

        Assert.Same(failure, exception.InnerException);
    }
}
