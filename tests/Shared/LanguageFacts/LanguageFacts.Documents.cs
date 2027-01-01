using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    [Theory]
    [InlineData("Thanks for your order, ${{ customer.name }}", "Thanks for your order, John Doe")]
    [InlineData("${{ customer.name }}, your order is ${{ order.id }}.", "John Doe, your order is 12345678901234567890.")]
    [InlineData("${{ order.items[0].price }} x ${{ order.items[0].quantity }}", "10.10 x 2")]
    [InlineData("${{ order.items[0].name }} + ' ' + ${{ customer.name }}", "pen + ' ' + John Doe")]
    [InlineData("Gift: ${{ order.items[0].quantity > 5 }}, phone: ${{ customer.phone }}", "Gift: false, phone: ")]
    [InlineData(
        "Second: ${{ order.items[1] }}",
        """Second: {"sku":"NB-02","name":"notebook","price":4.50,"quantity":1}""")]
    [InlineData("123", "123")]
    [InlineData("true", "true")]
    [InlineData("order id is 5", "order id is 5")]
    [InlineData("support@example.com", "support@example.com")]
    public void EvaluateString_TextAroundMarkersOrNoMarker_GivesText(string value, string expectedText)
    {
        JsonNode? result = EvaluateString(value, TestShop.CreateContext());

        Assert.Equal(expectedText, result?.GetValue<string>());
    }

    [Fact]
    public void EvaluateJson_NestedDocument_ChangesOnlyMarkedValues()
    {
        string json =
            """
            {
                "orderId": "${{ order.id }}",
                "subject": "Order for ${{ customer.name }}",
                "status": "confirmed",
                "copies": 3,
                "gift": false,
                "notes": null,
                "lines": [
                    "receipt",
                    "${{ order.items[0].quantity }}",
                    {
                        "items": "${{ order.items }}",
                        "label": "{{name}}"
                    }
                ]
            }
            """;
        string expectedJson =
            """
            {
                "orderId": 12345678901234567890,
                "subject": "Order for John Doe",
                "status": "confirmed",
                "copies": 3,
                "gift": false,
                "notes": null,
                "lines": [
                    "receipt",
                    2,
                    {
                        "items": [
                            {
                                "sku": "PEN-01",
                                "name": "pen",
                                "price": 10.10,
                                "quantity": 2
                            },
                            {
                                "sku": "NB-02",
                                "name": "notebook",
                                "price": 4.50,
                                "quantity": 1
                            }
                        ],
                        "label": "{{name}}"
                    }
                ]
            }
            """;

        JsonNode? result = EvaluateJson(json, TestShop.CreateContext());

        Assert.Equal(JsonNode.Parse(expectedJson)!.ToJsonString(), result?.ToJsonString());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void EvaluateJson_ExpressionsOnSeveralLines_GivesTheSameAsOnOneLine(string lineBreak)
    {
        string json =
            """
            {
                "first": "${{
                    order
                        .items[0]
                        .name
                }}",
                "subject": "Order ${{
                    order.id
                }} for ${{ customer.name }}",
                "lines": [
                    "${{
                        order.items[1].quantity
                            + 1
                    }}",
                    {
                        "gift": "${{
                            order.items[0].quantity > 5
                        }}"
                    }
                ]
            }
            """;
        string expectedJson =
            """
            {
                "first": "pen",
                "subject": "Order 12345678901234567890 for John Doe",
                "lines": [
                    2,
                    {
                        "gift": false
                    }
                ]
            }
            """;

        JsonNode? result = EvaluateJson(json.ReplaceLineEndings(lineBreak), TestShop.CreateContext());

        Assert.Equal(JsonNode.Parse(expectedJson)!.ToJsonString(), result?.ToJsonString());
    }

    [Fact]
    public void EvaluateJson_QuoteInAVariable_StaysInsideItsValue()
    {
        const string name = "John Doe\", \"vip\": \"yes";
        string json =
            """
            {
                "greeting": "Hi ${{ name }}",
                "name": "${{ name }}"
            }
            """;
        JsonObject expected = new()
        {
            ["greeting"] = "Hi " + name,
            ["name"] = name,
        };

        JsonNode? result = EvaluateJson(
            json,
            new ExpressionContext()
                .WithString("name", name));

        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(result!.ToJsonString())), result.ToJsonString());
    }

    // 64 levels is the deepest that a document can be, so a result that deep is given and one level more fails.
    [Theory]
    [InlineData("listOf", "listOf")]
    [InlineData("objectOf", "objectOf")]
    [InlineData("listOf", "objectOf")]
    public void Evaluate_ResultOfFunctionsAtTheDepthLimit_IsGivenAndOneLevelDeeperFails(string even, string odd)
    {
        LanguageCode<TLibrary> languageCode = WithNestingFunctions();
        JsonNode expected = Nest(42, 64, level => level % 2 == 0 ? even : odd);

        Assert.Equal(
            expected.ToJsonString(),
            Evaluate(NestCalls("answer()", 64, even, odd), languageCode: languageCode));
        Assert.Throws<JsonExpressionException>(() => Evaluate(
            NestCalls("answer()", 65, even, odd),
            languageCode: languageCode));
    }

    [Theory]
    [InlineData("listOf")]
    [InlineData("objectOf")]
    public void Evaluate_VariableAtTheDepthLimit_IsGivenAndOneLevelAroundItFails(string function)
    {
        LanguageCode<TLibrary> languageCode = WithNestingFunctions();
        JsonNode data = Nest(1, 64, _ => function);
        ExpressionContext atLimit = new ExpressionContext()
            .WithNode("data", data);
        ExpressionContext oneBelow = new ExpressionContext()
            .WithNode("data", Nest(1, 63, _ => function));

        Assert.Equal(data.ToJsonString(), Evaluate("data", atLimit));
        Assert.Equal(data.ToJsonString(), Evaluate($"{function}(data)", oneBelow, languageCode));
        Assert.Throws<JsonExpressionException>(() => Evaluate($"{function}(data)", atLimit, languageCode));
    }

    [Fact]
    public void EvaluateJson_DocumentAtTheDepthLimit_IsGivenAndOneLevelDeeperFails()
    {
        const string json =
            """
            [
                "${{ data }}"
            ]
            """;
        JsonNode expected = Nest(1, 64, _ => "listOf");
        ExpressionContext atLimit = new ExpressionContext()
            .WithNode("data", expected.DeepClone());
        ExpressionContext oneBelow = new ExpressionContext()
            .WithNode("data", Nest(1, 63, _ => "listOf"));

        Assert.Equal(expected.ToJsonString(), EvaluateJson(json, oneBelow)?.ToJsonString());
        Assert.Throws<JsonExpressionException>(() => EvaluateJson(json, atLimit));
    }

    private LanguageCode<TLibrary> WithNestingFunctions()
    {
        return NoCode
            .WithFunctions("answer", Texts.Answer)
            .WithFunctions("listOf", Texts.ListOf)
            .WithFunctions("objectOf", Texts.ObjectOf);
    }

    // The value inside that many arrays or objects. The function of level 0 is the outermost.
    private static JsonNode Nest(JsonNode value, int levels, Func<int, string> functionOfLevel)
    {
        JsonNode nested = value;
        for (int level = levels - 1; level >= 0; level--)
        {
            nested = functionOfLevel(level) == "listOf"
                ? new JsonArray(nested)
                : new JsonObject
                {
                    ["value"] = nested,
                };
        }

        return nested;
    }

    private static string NestCalls(string value, int levels, string even, string odd)
    {
        string nested = value;
        for (int level = levels - 1; level >= 0; level--)
        {
            nested = $"{(level % 2 == 0 ? even : odd)}({nested})";
        }

        return nested;
    }
}
