using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// Expressions on several lines, and with comments. In the rows of the theories, <c>&lt;br&gt;</c> stands for a line
/// break.
/// </summary>
public abstract partial class LanguageFacts<TLibrary>
{
    [Theory]
    [MemberData(nameof(SeveralLinesData.CommentsWithEachLineBreak), MemberType = typeof(SeveralLinesData))]
    public void Evaluate_ExpressionWithComments_GivesTheSameFromEveryMethod(
        string expression,
        string expectedJson,
        string lineBreak)
    {
        string value = "${{ " + expression.Replace("<br>", lineBreak, StringComparison.Ordinal) + " }}";

        Assert.Equal(expectedJson, EvaluateWithEveryMethod(value));
    }

    [Theory]
    [MemberData(nameof(SeveralLinesData.LineBreaks), MemberType = typeof(SeveralLinesData))]
    public void Evaluate_StatementsOrCallsOnSeveralLinesWithComments_GivesTheSameFromEveryMethod(string lineBreak)
    {
        string value = "${{" + lineBreak + Texts.TotalQuantityOnSeveralLines.ReplaceLineEndings(lineBreak) + lineBreak
            + "}}";

        Assert.Equal("3", EvaluateWithEveryMethod(value));
    }

    [Theory]
    [MemberData(nameof(SeveralLinesData.LineBreaks), MemberType = typeof(SeveralLinesData))]
    public void Evaluate_StatementsThatEndWithReturn_GiveTheSameFromEveryMethod(string lineBreak)
    {
        string value =
            """
            ${{
                var first = order.items[0].quantity; // 2
                var second = order.items[1].quantity;

                return first + second;
            }}
            """.ReplaceLineEndings(lineBreak);

        Assert.Equal("3", EvaluateWithEveryMethod(value));
    }

    [Fact]
    public void Evaluate_LineBreakInsideStringOfExpression_IsInTheResult()
    {
        string value = "${{\n" + Texts.NamesOnTwoLines + "\n}}";

        Assert.Equal("\"pen\\nand }} notebook\"", EvaluateWithEveryMethod(value));
    }

    [Fact]
    public void Evaluate_LineCommentBeforeTheEndOnTheSameLine_GivesTheValue()
    {
        Assert.Equal("12345678901234567890", Evaluate("order.id // the id", TestShop.CreateContext()));
    }

    [Theory]
    [MemberData(nameof(SeveralLinesData.LineBreaks), MemberType = typeof(SeveralLinesData))]
    public void Evaluate_FunctionAndLibraryCalledOnSeveralLines_GivesTheSameFromEveryMethod(string lineBreak)
    {
        string value =
            """
            ${{
                twice(
                    order.items[0].quantity // 2
                ) + shop
                    .twice(
                        /* 1 */
                        order.items[1].quantity)
            }}
            """.ReplaceLineEndings(lineBreak);
        LanguageCode<TLibrary> languageCode = WithShop()
            .WithFunctions("twice", Texts.Twice);

        Assert.Equal("6", EvaluateWithEveryMethod(value, languageCode));
    }

    // A tab is one column, as a space is.
    [Theory]
    [MemberData(nameof(SeveralLinesData.LineBreaks), MemberType = typeof(SeveralLinesData))]
    public void EvaluateJson_SyntaxErrorAfterTabs_NamesItsLineAndColumn(string lineBreak)
    {
        string json = "[\"${{<br>\torder.id +<br><br>\t\t)<br>}}\"]".Replace("<br>", lineBreak, StringComparison.Ordinal);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateJson(json, TestShop.CreateContext()));

        Assert.Contains("3:3", exception.InnerException?.Message, StringComparison.Ordinal);
    }

    // Each expression counts its own lines, whatever comes before it in the value.
    [Fact]
    public void EvaluateJson_SyntaxErrorInSecondMarker_NamesTheLineAndColumnInThatExpression()
    {
        string json =
            """
            {
                "subject": "Order ${{
                    order.id
                }} for ${{
                    customer.name +
                  )
                }}"
            }
            """;

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateJson(json, TestShop.CreateContext()));

        Assert.Equal("$.subject", exception.Path);
        Assert.Equal("customer.name +\n      )", exception.Expression);
        Assert.Contains("2:7", exception.InnerException?.Message, StringComparison.Ordinal);
    }

    // Gives the result as JSON text, after checking that EvaluateString, EvaluateNode and EvaluateJson agree. The
    // JSON text has the value as it is typed there, with its quotes and backslashes.
    private string EvaluateWithEveryMethod(string value, LanguageCode<TLibrary>? languageCode = null)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        JsonExpressionEvaluator evaluator = CreateEvaluator(languageCode);
        JsonObject document = new()
        {
            ["value"] = value,
        };
        string json = "{\"value\":\"" + value + "\"}";

        string fromString = ToJson(evaluator.EvaluateString(value, expressionContext, TestToken));
        string fromNode = ToJson(evaluator.EvaluateNode(document, expressionContext, TestToken)?["value"]);
        string fromJson = ToJson(evaluator.EvaluateJson(json, expressionContext, TestToken)?["value"]);

        Assert.Equal(fromString, fromNode);
        Assert.Equal(fromString, fromJson);

        return fromString;
    }

    private static string ToJson(JsonNode? node)
    {
        return node?.ToJsonString() ?? "null";
    }
}
