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
        JsonExpressionEvaluator evaluator = new(language, WithEvaluationTimeout(TimeSpan.FromSeconds(2)));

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

    // The token's timer is 30 real seconds away, so only the elapsed time can end the evaluation.
    [Theory]
    [InlineData(1, "$[0]", "a")]
    [InlineData(2, "$[1]", "b")]
    [InlineData(3, "$[2]", "c")]
    public void EvaluateJson_DeadlinePassedDuringAnExpressionBeforeTimerFires_ThrowsEvaluationTimeoutThere(
        int slowCall,
        string expectedPath,
        string expectedExpression)
    {
        ManualTimeProvider timeProvider = new();
        int calls = 0;
        FakeLanguage language = new(expression =>
        {
            calls++;

            if (calls == slowCall)
            {
                timeProvider.Advance(TimeSpan.FromSeconds(30));
            }

            return JsonValue.Create(expression);
        });
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(
                ThreeExpressions,
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        TimeoutException inner = Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("The evaluation did not finish within 00:00:30.", inner.Message);
        Assert.Equal(
            $"The evaluation did not finish within 00:00:30. It stopped at the 'Fake' expression at "
            + $"'{expectedPath}'.",
            exception.Message);
        Assert.Equal(expectedPath, exception.Path);
        Assert.Equal(expectedExpression, exception.Expression);
        Assert.Equal(slowCall, language.Calls.Count);
    }

    // Time passes each time the clock is read: at the start, and before and after each expression. So the deadline
    // passes between the first expression and the second.
    [Fact]
    public void EvaluateJson_DeadlinePassedBetweenExpressions_DoesNotStartTheNextExpression()
    {
        ManualTimeProvider timeProvider = new(advanceOnRead: TimeSpan.FromSeconds(10));
        FakeLanguage language = new();
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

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

    [Theory]
    [InlineData("${{ a }}")]
    [InlineData("<${{ a }}>")]
    [InlineData("${{ a }} and ${{ b }}")]
    public void EvaluateString_CallerCancelsDuringAnExpressionOfALanguageThatIgnoresIt_ThrowsOperationCanceled(
        string value)
    {
        using CancellationTokenSource caller = new();
        FakeLanguage language = new(expression =>
        {
            caller.Cancel();

            return JsonValue.Create(expression);
        });
        JsonExpressionEvaluator evaluator = new(language);

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateString(value, new ExpressionContext(), caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
        Assert.Equal(["a"], language.Calls);
    }

    [Fact]
    public void EvaluateString_CallerCancelsAndTheLanguageThrowsAnotherException_ThrowsOperationCanceled()
    {
        using CancellationTokenSource caller = new();
        FakeLanguage language = new(_ =>
        {
            caller.Cancel();

            throw new FormatException();
        });
        JsonExpressionEvaluator evaluator = new(language);

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateString("${{ a }}", new ExpressionContext(), caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
        Assert.IsType<FormatException>(exception.InnerException);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EvaluateString_CallerCancelsWhileTheDeadlineIsChecked_ThrowsOperationCanceled(bool languageThrows)
    {
        using CancellationTokenSource caller = new();
        ManualTimeProvider timeProvider = new();
        FakeLanguage language = new(expression =>
        {
            timeProvider.Advance(TimeSpan.FromSeconds(30));
            timeProvider.OnRead = caller.Cancel;

            return languageThrows ? throw new FormatException() : JsonValue.Create(expression);
        });
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateString("${{ a }}", new ExpressionContext(), caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
    }

    // The token's timer is 30 real seconds away, so only the elapsed time can end the evaluation.
    [Fact]
    public void EvaluateString_DeadlinePassedAndTheLanguageThrowsAnotherException_ThrowsEvaluationTimeout()
    {
        ManualTimeProvider timeProvider = new();
        FakeLanguage language = new(_ =>
        {
            timeProvider.Advance(TimeSpan.FromSeconds(30));

            throw new FormatException();
        });
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateString(
                "${{ a }}",
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        TimeoutException inner = Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("The evaluation did not finish within 00:00:30.", inner.Message);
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
            WithEvaluationTimeout(Timeout.InfiniteTimeSpan),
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
            WithEvaluationTimeout(Timeout.InfiniteTimeSpan));

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateJson(ThreeExpressions, new ExpressionContext(), caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    [InlineData(uint.MaxValue)]
    public void Constructor_EvaluationTimeoutThatIsNotAllowed_ThrowsNamingTheOption(long milliseconds)
    {
        JsonExpressionEvaluatorOptions options = WithEvaluationTimeout(TimeSpan.FromMilliseconds(milliseconds));

        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => new JsonExpressionEvaluator(new FakeLanguage(), options));

        Assert.Equal("options.EvaluationTimeout", exception.ParamName);
        Assert.StartsWith(
            "The option 'EvaluationTimeout' must be positive and at most about 49 days, or Timeout.InfiniteTimeSpan.",
            exception.Message,
            StringComparison.Ordinal);
    }

    private static JsonExpressionEvaluatorOptions WithEvaluationTimeout(TimeSpan evaluationTimeout)
    {
        return new JsonExpressionEvaluatorOptions
        {
            EvaluationTimeout = evaluationTimeout,
        };
    }
}
