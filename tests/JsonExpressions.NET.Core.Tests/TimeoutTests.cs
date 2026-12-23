using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class TimeoutTests
{
    private const string ThreeExpressions =
        """
        [
            "${{ a }}",
            "${{ b }}",
            "${{ c }}"
        ]
        """;

    [Fact]
    public void EvaluateJson_TimeoutDuringSecondExpression_ThrowsWithItsPath()
    {
        FakeLanguage language = new(blockOnCall: 2);
        JsonExpressionEvaluator evaluator = new(language, WithDocumentTimeout(TimeSpan.FromSeconds(2)));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(
                ThreeExpressions,
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("$[1]", exception.Path);
        Assert.Equal("b", exception.Expression);
        Assert.Equal("Fake", exception.Language);
        Assert.Equal(["a", "b"], language.Calls);
    }

    [Fact]
    public void EvaluateJson_LanguageIgnoresTimeout_ThrowsAtNextExpression()
    {
        FakeLanguage language = new(blockOnCall: 1, ignoresCancellation: true);
        JsonExpressionEvaluator evaluator = new(language, WithDocumentTimeout(TimeSpan.FromSeconds(1)));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(
                ThreeExpressions,
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("$[1]", exception.Path);
        Assert.Equal("b", exception.Expression);
        Assert.Equal(["a"], language.Calls);
    }

    // The token's timer is 30 real seconds away, so only the elapsed time can end the document.
    [Fact]
    public void EvaluateJson_DeadlinePassedBeforeTimerFires_ThrowsDocumentTimeout()
    {
        ManualTimeProvider timeProvider = new();
        FakeLanguage language = new(expression =>
        {
            timeProvider.Advance(TimeSpan.FromSeconds(30));

            return JsonValue.Create(expression);
        });
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(
                ThreeExpressions,
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        TimeoutException inner = Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("The document did not finish evaluating within 00:00:30.", inner.Message);
        Assert.Equal("$[1]", exception.Path);
        Assert.Equal("b", exception.Expression);
        Assert.Equal(["a"], language.Calls);
    }

    [Fact]
    public void EvaluateJson_InfiniteTimeoutAfterLongTime_Completes()
    {
        ManualTimeProvider timeProvider = new();
        FakeLanguage language = new(expression =>
        {
            timeProvider.Advance(TimeSpan.FromDays(100));

            return JsonValue.Create(expression);
        });
        JsonExpressionEvaluator evaluator = new(
            language,
            WithDocumentTimeout(Timeout.InfiniteTimeSpan),
            timeProvider);

        JsonNode? result = evaluator.EvaluateJson(
            ThreeExpressions,
            new ExpressionContext(),
            TestContext.Current.CancellationToken);

        Assert.Equal(3, result!.AsArray().Count);
    }

    [Fact]
    public void EvaluateJson_CallerCancelsDuringExpression_ThrowsOperationCanceled()
    {
        using CancellationTokenSource caller = new();
        caller.CancelAfter(TimeSpan.FromMilliseconds(50));
        JsonExpressionEvaluator evaluator = new(
            new FakeLanguage(blockOnCall: 1),
            WithDocumentTimeout(Timeout.InfiniteTimeSpan));

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateJson(ThreeExpressions, new ExpressionContext(), caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Constructor_NonPositiveDocumentTimeout_Throws(int milliseconds)
    {
        JsonExpressionEvaluatorOptions options = WithDocumentTimeout(TimeSpan.FromMilliseconds(milliseconds));

        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonExpressionEvaluator(new FakeLanguage(), options));
    }

    [Fact]
    public void Constructor_DocumentTimeoutBeyondTimerLimit_Throws()
    {
        JsonExpressionEvaluatorOptions options = WithDocumentTimeout(TimeSpan.MaxValue);

        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonExpressionEvaluator(new FakeLanguage(), options));
    }

    private static JsonExpressionEvaluatorOptions WithDocumentTimeout(TimeSpan documentTimeout)
    {
        return new JsonExpressionEvaluatorOptions
        {
            DocumentTimeout = documentTimeout,
        };
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            return _timestamp;
        }

        public void Advance(TimeSpan elapsed)
        {
            _timestamp += elapsed.Ticks;
        }
    }
}
