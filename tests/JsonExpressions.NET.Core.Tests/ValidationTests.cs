using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ValidationTests
{
    private const string ThreeExpressions =
        """
        [
            "${{ a }}",
            "${{ b }}",
            "${{ c }}"
        ]
        """;

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void ValidateJson_SeveralMistakes_GivesOneForEachExpressionInDocumentOrder()
    {
        string json =
            """
            {
                "a": "${{ broken 1 }} and ${{ fine }} and ${{ broken 2 }}",
                "b": [
                    "text",
                    "${{ fine }} ${{ }} ${{ broken 3 }}",
                    "${{ broken 4 }}"
                ],
                "c": "${{ 'open }}",
                "d": 1,
                "e": "${{ broken 5 }}"
            }
            """;
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(FailWhenBroken));

        IReadOnlyList<JsonExpressionError> errors = evaluator.ValidateJson(json, [], TestToken);

        Assert.Equal(
            [
                ("$.a", "broken 1"),
                ("$.a", "broken 2"),
                ("$.b[1]", "${{ fine }} ${{ }} ${{ broken 3 }}"),
                ("$.b[2]", "broken 4"),
                ("$.c", "${{ 'open }}"),
                ("$.e", "broken 5"),
            ],
            errors.Select(error => (error.Path, error.Expression)));
    }

    [Fact]
    public void ValidateNode_LanguageThrows_ErrorHasWhatItThrew()
    {
        FormatException failure = new("secret detail");
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(exception: failure));
        JsonObject document = new()
        {
            ["a"] = "${{ boom }}",
        };

        JsonExpressionError error = Assert.Single(evaluator.ValidateNode(document, [], TestToken));

        Assert.Equal("The expression at '$.a' failed in the 'Fake' language.", error.Message);
        Assert.Equal("$.a", error.Path);
        Assert.Equal("boom", error.Expression);
        Assert.Equal("Fake", error.Language);
        Assert.Same(failure, error.Exception);
    }

    [Theory]
    [InlineData("${{ open")]
    [InlineData("${{ }}")]
    public void ValidateString_MarkerThatCannotBeRead_GivesTheErrorOfEvaluate(string value)
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateString(value, new ExpressionContext(), TestToken));

        JsonExpressionError error = Assert.Single(evaluator.ValidateString(value, [], TestToken));

        Assert.Equal(exception.Message, error.Message);
        Assert.Equal(value, error.Expression);
        Assert.Null(error.Language);
        Assert.Null(error.Exception);
    }

    [Fact]
    public void Validate_NothingToReport_GivesAnEmptyListAndKeepsTheDocument()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());
        JsonNode document = JsonNode.Parse(ThreeExpressions)!;

        Assert.Empty(evaluator.ValidateNode(document, [], TestToken));
        Assert.Empty(evaluator.ValidateNode(null, [], TestToken));
        Assert.Empty(evaluator.ValidateJson("1", [], TestToken));
        Assert.Empty(evaluator.ValidateString("text", [], TestToken));
        Assert.Equal(JsonNode.Parse(ThreeExpressions)!.ToJsonString(), document.ToJsonString());
    }

    [Fact]
    public void ValidateString_NameGivenTwice_LanguageGetsEachNameOnce()
    {
        FakeLanguage language = new();

        new JsonExpressionEvaluator(language).ValidateString("${{ a }}", ["order", "Order", "order"], TestToken);

        Assert.Equal(["Order", "order"], language.LastVariableNames!.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("line-total")]
    public void Validate_NameThatIsNotValid_ThrowsBeforeTheLanguageRuns(string? name)
    {
        FakeLanguage language = new();
        JsonExpressionEvaluator evaluator = new(language);
        string[] variableNames = ["order", name!];

        ArgumentException[] exceptions =
        [
            Assert.Throws<ArgumentException>(
                "variableNames",
                () => evaluator.ValidateJson(ThreeExpressions, variableNames, TestToken)),
            Assert.Throws<ArgumentException>(
                "variableNames",
                () => evaluator.ValidateNode(JsonValue.Create("${{ a }}"), variableNames, TestToken)),
            Assert.Throws<ArgumentException>(
                "variableNames",
                () => evaluator.ValidateString("${{ a }}", variableNames, TestToken)),
        ];

        Assert.All(
            exceptions,
            exception => Assert.StartsWith(
                $"'{name}' is not a valid name.",
                exception.Message,
                StringComparison.Ordinal));
        Assert.Empty(language.Calls);
    }

    [Fact]
    public void Validate_NullArgument_ThrowsNamingIt()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        Assert.Throws<ArgumentNullException>("json", () => evaluator.ValidateJson(null!, [], TestToken));
        Assert.Throws<ArgumentNullException>("variableNames", () => evaluator.ValidateJson("1", null!, TestToken));
        Assert.Throws<ArgumentNullException>("variableNames", () => evaluator.ValidateNode(1, null!, TestToken));
        Assert.Throws<ArgumentNullException>("value", () => evaluator.ValidateString(null!, [], TestToken));
        Assert.Throws<ArgumentNullException>("variableNames", () => evaluator.ValidateString("x", null!, TestToken));
    }

    [Theory]
    [InlineData("""{ "a": 1, }""")]
    [InlineData("""{ "a": "${{ "open }" }""")]
    public void ValidateJson_TextThatIsNotJson_ThrowsAsEvaluateJsonDoes(string json)
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());
        JsonException expected = Assert.ThrowsAny<JsonException>(
            () => evaluator.EvaluateJson(json, new ExpressionContext(), TestToken));

        JsonException exception = Assert.ThrowsAny<JsonException>(() => evaluator.ValidateJson(json, [], TestToken));

        Assert.Equal(expected.Message, exception.Message);
    }

    [Fact]
    public void ValidateJson_TimeoutDuringSecondExpression_ThrowsWithItsPath()
    {
        JsonExpressionEvaluatorOptions options = new()
        {
            DocumentTimeout = TimeSpan.FromSeconds(2),
        };
        FakeLanguage language = new(blockOnCall: 2);
        JsonExpressionEvaluator evaluator = new(language, options);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.ValidateJson(ThreeExpressions, [], TestToken));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("$[1]", exception.Path);
        Assert.Equal(["a", "b"], language.Calls);
    }

    // The token's timer is 30 real seconds away, so only the elapsed time can end the document.
    [Fact]
    public void ValidateJson_DeadlinePassedWhileTheLanguageFindsAMistake_ThrowsTheTimeout()
    {
        ManualTimeProvider timeProvider = new();
        FakeLanguage language = new(_ =>
        {
            timeProvider.Advance(TimeSpan.FromSeconds(30));

            throw new FormatException();
        });
        JsonExpressionEvaluator evaluator = new(language, options: null, timeProvider);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.ValidateJson(ThreeExpressions, [], TestToken));

        TimeoutException inner = Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal("The document did not finish within 00:00:30.", inner.Message);
        Assert.Equal(["a"], language.Calls);
    }

    [Fact]
    public void ValidateJson_CallerCancelsWhileTheLanguageFindsAMistake_ThrowsOperationCanceled()
    {
        using CancellationTokenSource caller = new();
        FakeLanguage language = new(_ =>
        {
            caller.Cancel();

            throw new FormatException();
        });
        JsonExpressionEvaluator evaluator = new(language);

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.ValidateJson(ThreeExpressions, [], caller.Token));

        Assert.Equal(caller.Token, exception.CancellationToken);
        Assert.Equal(["a"], language.Calls);
    }

    private static JsonNode? FailWhenBroken(string expression)
    {
        return expression.StartsWith("broken", StringComparison.Ordinal)
            ? throw new FormatException(expression)
            : null;
    }
}
