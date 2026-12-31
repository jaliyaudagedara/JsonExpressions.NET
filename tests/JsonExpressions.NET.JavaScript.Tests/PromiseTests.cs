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

    // Straight from the language: the evaluator would make a cancellation of any exception.
    [Theory]
    [InlineData("new Promise(() => {})")]
    [InlineData("while (true) {}")]
    public void Evaluate_TokenCancelledWhileItRuns_ThrowsOperationCanceledException(string expression)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TestEvaluator.GenerousBound,
            MaxStatements = TestEvaluator.ManyStatements,
        };
        IExpressionLanguage language = new JavaScriptExpressionLanguage(options);
        using CancellationTokenSource caller = new(TimeSpan.FromMilliseconds(100));

        Assert.ThrowsAny<OperationCanceledException>(
            () => language.Evaluate(expression, new ExpressionContext(), caller.Token));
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
