using System.Diagnostics;
using System.Text.Json.Nodes;
using Jint;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class PromiseTests
{
    [Fact]
    public void Evaluate_FulfilledPromise_ReturnsItsValue()
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ Promise.resolve(42) }}");

        Assert.Equal("42", result?.ToJsonString());
    }

    // 1.5 seconds of code and a whole time limit after it would be 3.5 seconds.
    [Fact]
    public void Evaluate_PromiseThatNeverSettlesAfterSlowCode_GetsOnlyTheTimeThatIsLeft()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(4),
            MaxMemoryBytes = int.MaxValue,
            MaxStatements = TestEvaluator.ManyStatements,
        };
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
            "${{ for (let start = Date.now(); Date.now() - start < 3000;) {} new Promise(() => {}) }}",
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.InRange(stopwatch.Elapsed, TimeSpan.FromSeconds(3.9), TimeSpan.FromSeconds(6.5));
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

        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
            "${{ (async () => { await later(); return call(); })() }}",
            options);

        Assert.Same(failure, exception.InnerException);
    }
}
