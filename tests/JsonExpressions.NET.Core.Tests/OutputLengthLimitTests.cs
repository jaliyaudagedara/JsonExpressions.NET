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
    public void EvaluateString_OutputLength_IsAllowedUpToMaxOutputLength(string template, int length)
    {
        Assert.Null(Record.Exception(() => EvaluateString(WithMaxOutputLength(length), template)));
        Assert.Throws<JsonExpressionException>(() => EvaluateString(WithMaxOutputLength(length - 1), template));
    }

    [Theory]
    [InlineData("${{ text }}")]
    [InlineData("<${{ text }}>")]
    public void EvaluateNode_ResultsTogetherOverMaxOutputLength_ThrowsAtTheOneThatCrossesIt(string template)
    {
        JsonExpressionEvaluator evaluator = WithMaxOutputLength(25);
        JsonArray document = [template, template, template];

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateNode(evaluator, document));

        Assert.Equal("$[2]", exception.Path);
        Assert.Equal("text", exception.Expression);
        Assert.Equal("Fake", exception.Language);
        Assert.Contains("MaxOutputLength", exception.Message, StringComparison.Ordinal);
        Assert.Contains("25", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("abcdefghij", exception.ToString(), StringComparison.Ordinal);
        InvalidOperationException inner = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains("limit of 25 characters", inner.Message, StringComparison.Ordinal);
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

        JsonNode? result = EvaluateNode(WithMaxOutputLength(10), document);

        Assert.NotNull(result);
    }

    [Fact]
    public void EvaluateString_SecondCall_IsCountedSeparately()
    {
        JsonExpressionEvaluator evaluator = WithMaxOutputLength(12);

        EvaluateString(evaluator, "${{ text }}");
        JsonNode? result = EvaluateString(evaluator, "${{ text }}");

        Assert.NotNull(result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveMaxOutputLength_Throws(int maxOutputLength)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WithMaxOutputLength(maxOutputLength));
    }

    [Fact]
    public void MaxOutputLength_Default_Is16Mi()
    {
        Assert.Equal(16_777_216, new JsonExpressionEvaluatorOptions().MaxOutputLength);
    }

    private static JsonExpressionEvaluator WithMaxOutputLength(int maxOutputLength)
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
