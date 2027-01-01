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

        // Its time never passes, so only the timer of the token can end the evaluation.
        ManualTimeProvider timeProvider = new();
        JsonExpressionEvaluator evaluator = new(
            language,
            WithEvaluationTimeout(TimeSpan.FromSeconds(2)),
            timeProvider);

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

    // Time passes each time the clock is read: at the start, after the JSON is read, before the end of each marker is
    // looked for, and before and after each expression. So the deadline passes between the first expression and the second.
    [Fact]
    public void EvaluateJson_DeadlinePassedBetweenExpressions_DoesNotStartTheNextExpression()
    {
        ManualTimeProvider timeProvider = new(advanceOnRead: TimeSpan.FromSeconds(5));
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

    // With plain quotes, the text is not valid JSON, and its markers are read before there is a document.
    [Fact]
    public void EvaluateJson_DeadlinePassedWhileTheTextIsRead_ThrowsEvaluationTimeoutForTheDocument()
    {
        ManualTimeProvider timeProvider = new();
        int codes = 0;
        EndFindingLanguage language = new(code =>
        {
            codes++;
            timeProvider.Advance(TimeSpan.FromSeconds(15));

            return code.IndexOf("}}", StringComparison.Ordinal);
        });
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(
                """["${{ "a" }}", "${{ "b" }}", "${{ "c" }}", "${{ "d" }}"]""",
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        TimeoutException inner = Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("The evaluation did not finish within 00:00:30.", inner.Message);
        Assert.Equal(
            "The evaluation did not finish within 00:00:30. It stopped while it read the JSON.",
            exception.Message);
        Assert.Equal("$", exception.Path);
        Assert.Equal(string.Empty, exception.Expression);
        Assert.Equal("Lexing", exception.Language);
        Assert.Equal(2, codes);
        Assert.Empty(language.Calls);
    }

    [Theory]
    [InlineData("""["${{ a }}"]""")]
    [InlineData("""["a"]""")]
    public void EvaluateJson_DeadlinePassedWhileValidJsonIsRead_ThrowsEvaluationTimeoutForTheDocument(string json)
    {
        ManualTimeProvider timeProvider = new(advanceOnRead: TimeSpan.FromSeconds(30));
        FakeLanguage language = new();
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(json, new ExpressionContext(), TestContext.Current.CancellationToken));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("$", exception.Path);
        Assert.Equal(string.Empty, exception.Expression);
        Assert.Empty(language.Calls);
    }

    // The clock is read at the start and for each object and array, and a last time at the end.
    [Theory]
    [InlineData("[[], {}, []]", 5)]
    [InlineData("""{ "a": { "b": [] } }""", 5)]
    [InlineData("[1, 2, 3]", 3)]
    [InlineData("1", 2)]
    public void EvaluateNode_DeadlinePassedInJsonWithoutExpressions_ThrowsEvaluationTimeoutForTheDocument(
        string json,
        int clockReads)
    {
        JsonNode? node = JsonNode.Parse(json);

        for (int read = 1; read < clockReads; read++)
        {
            ManualTimeProvider timeProvider = new(advanceOnRead: TimeSpan.FromSeconds(30.0 / read));
            JsonExpressionEvaluator evaluator = new(new FakeLanguage(), options: null, timeProvider);

            JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
                () => evaluator.EvaluateNode(node, new ExpressionContext(), TestContext.Current.CancellationToken));

            Assert.IsType<TimeoutException>(exception.InnerException);
            Assert.Equal("$", exception.Path);
            Assert.Equal(string.Empty, exception.Expression);
        }
    }

    [Fact]
    public void EvaluateNode_CallerCancelsInJsonWithoutExpressions_ThrowsOperationCanceled()
    {
        using CancellationTokenSource caller = new();
        int reads = 0;
        ManualTimeProvider timeProvider = new()
        {
            OnRead = () =>
            {
                reads++;

                if (reads == 3)
                {
                    caller.Cancel();
                }
            },
        };
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(), options: null, timeProvider);
        JsonNode? node = JsonNode.Parse("[[], [], [], []]");

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateNode(node, new ExpressionContext(), caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
        Assert.Equal(3, reads);
    }

    [Fact]
    public void EvaluateString_DeadlinePassedWhileItsMarkersAreRead_ThrowsEvaluationTimeoutWithTheString()
    {
        ManualTimeProvider timeProvider = new();
        EndFindingLanguage language = new(code =>
        {
            timeProvider.Advance(TimeSpan.FromSeconds(15));

            return code.IndexOf("}}", StringComparison.Ordinal);
        });
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);
        const string value = "${{ a }} ${{ b }} ${{ c }} ${{ d }}";

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateString(value, new ExpressionContext(), TestContext.Current.CancellationToken));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal(value, exception.Expression);
        Assert.Equal(2, language.CodeLengths.Count);
        Assert.Empty(language.Calls);
    }

    [Theory]
    [InlineData("""["${{ "a" }}", "${{ "b" }}"]""")]
    [InlineData("""["${{ a }}", "${{ b }}"]""")]
    public void EvaluateJson_CallerCancelsWhileTheTextIsRead_ThrowsOperationCanceled(string json)
    {
        using CancellationTokenSource caller = new();
        EndFindingLanguage language = new(code =>
        {
            caller.Cancel();

            return code.IndexOf("}}", StringComparison.Ordinal);
        });
        JsonExpressionEvaluator evaluator = new(language);

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateJson(json, new ExpressionContext(), caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
        Assert.Single(language.CodeLengths);
        Assert.Empty(language.Calls);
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
