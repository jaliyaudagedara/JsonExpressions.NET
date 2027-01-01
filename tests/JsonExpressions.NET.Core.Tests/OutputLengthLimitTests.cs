using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class OutputLengthLimitTests
{
    // As JSON, "text" is 12 characters and "item" is 7. Unquoted, "text" is 10.
    private const string ResultsJson =
        """
        {
            "text": "abcdefghij",
            "item": {
                "a": 1
            },
            "accented": "\u00e9\u00e9\u00e9",
            "emoji": "\ud83d\ude00",
            "face": {
                "e": "\ud83d\ude00"
            },
            "nothing": null
        }
        """;

    [Theory]
    [InlineData("${{ text }}", 12)]
    [InlineData("${{ item }}", 7)]
    [InlineData("${{ accented }}", 5)]
    [InlineData("${{ nothing }}", 4)]
    [InlineData("<${{ text }}>", 10)]
    [InlineData("<${{ item }}>", 7)]
    [InlineData("<${{ accented }}>", 3)]
    [InlineData("${{ emoji }}", 14)]
    [InlineData("<${{ emoji }}>", 2)]
    [InlineData("<${{ face }}>", 20)]
    [InlineData("<${{ text }}${{ text }}>", 20)]
    public void EvaluateString_OutputLength_IsAllowedUpToMaxOutputLength(string value, int length)
    {
        Assert.Null(Record.Exception(() => EvaluateString(CreateEvaluator(length), value)));
        Assert.Throws<JsonExpressionException>(() => EvaluateString(CreateEvaluator(length - 1), value));
    }

    [Theory]
    [InlineData("${{ text }}")]
    [InlineData("<${{ text }}>")]
    public void EvaluateNode_ResultsTogetherOverMaxOutputLength_ThrowsAtTheOneThatCrossesIt(string value)
    {
        JsonExpressionEvaluator evaluator = CreateEvaluator(25);
        JsonArray document = [value, value, value];

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateNode(evaluator, document));

        Assert.Equal("$[2]", exception.Path);
        Assert.Equal("text", exception.Expression);
        Assert.Equal("Fake", exception.Language);
        Assert.Equal(
            "The expressions produced more than 25 characters, the MaxOutputLength limit. It stopped at the 'Fake' "
            + "expression at '$[2]'.",
            exception.Message);
        Assert.DoesNotContain("abcdefghij", exception.ToString(), StringComparison.Ordinal);
        InvalidOperationException inner = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal("The output is longer than the limit of 25 characters.", inner.Message);
    }

    [Fact]
    public void EvaluateNode_LiteralsAndStructure_DoNotCount()
    {
        JsonNode document = JsonNode.Parse(
            """
            {
                "a long property name": "a long literal string",
                "items": [
                    1234567890,
                    "literal around ${{ text }} a marker"
                ]
            }
            """)!;

        JsonNode? result = EvaluateNode(CreateEvaluator(10), document);

        Assert.NotNull(result);
    }

    [Fact]
    public void EvaluateString_SecondCall_IsCountedSeparately()
    {
        JsonExpressionEvaluator evaluator = CreateEvaluator(12);

        EvaluateString(evaluator, "${{ text }}");
        JsonNode? result = EvaluateString(evaluator, "${{ text }}");

        Assert.NotNull(result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveMaxOutputLength_ThrowsNamingTheOption(int maxOutputLength)
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateEvaluator(maxOutputLength));

        Assert.Equal("options.MaxOutputLength", exception.ParamName);
    }

    private static JsonExpressionEvaluator CreateEvaluator(int maxOutputLength)
    {
        FakeLanguage language = new(expression => JsonNode.Parse(ResultsJson)![expression]);
        JsonExpressionEvaluatorOptions options = new()
        {
            MaxOutputLength = maxOutputLength,
        };

        return new JsonExpressionEvaluator(language, options);
    }

    private static JsonNode? EvaluateNode(JsonExpressionEvaluator evaluator, JsonNode node)
    {
        return evaluator.EvaluateNode(node, new ExpressionContext(), TestContext.Current.CancellationToken);
    }

    private static JsonNode? EvaluateString(JsonExpressionEvaluator evaluator, string value)
    {
        return evaluator.EvaluateString(value, new ExpressionContext(), TestContext.Current.CancellationToken);
    }
}
