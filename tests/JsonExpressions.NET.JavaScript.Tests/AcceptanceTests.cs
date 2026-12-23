using System.Text.Json.Nodes;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class AcceptanceTests
{
    [Theory]
    [InlineData("${{ order.items[0].quantity }}", "2")]
    [InlineData("${{ store.freeShippingOver > order.items[0].price }}", "true")]
    [InlineData("Thanks for your order, ${{ customer.name }}", "\"Thanks for your order, Ana\"")]
    [InlineData(
        "${{ var gift = JSON.parse(order.giftOptions); gift.fee = 2.5; gift }}",
        """{"wrap":"paper","fee":2.5}""")]
    [InlineData(
        "${{ order.items }}",
        """[{"sku":"PEN-01","name":"pen","price":10.10,"quantity":2},{"sku":"NB-02","name":"notebook","price":4.50,"quantity":1}]""")]
    [InlineData("${{ parseFloat(customer.storeCredit) + 50 }}", "92.5")]
    [InlineData("${{ new Date(order.placedAt).toISOString() }}", "\"2026-12-22T09:30:00.000Z\"")]
    [InlineData("123", "\"123\"")]
    [InlineData("true", "\"true\"")]
    [InlineData("order id is 5", "\"order id is 5\"")]
    [InlineData("support@example.com", "\"support@example.com\"")]
    [InlineData("${{ order.items[0].price }}", "10.10")]
    [InlineData("${{ order.id }}", "12345678901234567890")]
    [InlineData("${{ order.items.length }}", "2")]
    [InlineData("${{ customer.phone }}", "null")]
    [InlineData("${{ order.constructor }}", "null")]
    [InlineData("${{ order.items[2] }}", "null")]
    [InlineData("${{ order.items['0'] }}", """{"sku":"PEN-01","name":"pen","price":10.10,"quantity":2}""")]
    public void Evaluate_UseCase_ReturnsExpectedJson(string template, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(template, context: TestShop.CreateContext());

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    // The README quick start, kept identical so the README cannot drift from the library.
    [Fact]
    public void EvaluateJson_ReadmeQuickStart_GivesDocumentedResult()
    {
        JsonNode? order = JsonNode.Parse(
            """
            {
                "items": [
                    {
                        "price": 10.10,
                        "quantity": 2
                    },
                    {
                        "price": 4.50,
                        "quantity": 1
                    }
                ]
            }
            """);
        JsonNode? customer = JsonNode.Parse(
            """
            {
                "name": "Ana"
            }
            """);
        ExpressionContext context = new ExpressionContext()
            .WithData("order", order)
            .WithData("customer", customer);
        string template =
            """
            {
                "greeting": "Hi ${{ customer.name }}",
                "firstPrice": "${{ order.items[0].price }}",
                "itemCount": "${{ order.items.length }}",
                "subtotal": "${{ order.items.reduce((sum, item) => sum + item.price * item.quantity, 0) }}",
                "replyTo": "support@example.com"
            }
            """;
        string expectedJson =
            """
            {
                "greeting": "Hi Ana",
                "firstPrice": 10.10,
                "itemCount": 2,
                "subtotal": 24.7,
                "replyTo": "support@example.com"
            }
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(template, context);

        Assert.Equal(JsonNode.Parse(expectedJson)!.ToJsonString(), result?.ToJsonString());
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
                    "${{ order.items.length }}",
                    {
                        "credit": "${{ parseFloat(customer.storeCredit) + 50 }}",
                        "label": "{{name}}"
                    }
                ]
            }
            """;
        string expectedJson =
            """
            {
                "orderId": 12345678901234567890,
                "subject": "Order for Ana",
                "status": "confirmed",
                "copies": 3,
                "gift": false,
                "notes": null,
                "lines": [
                    "receipt",
                    2,
                    {
                        "credit": 92.5,
                        "label": "{{name}}"
                    }
                ]
            }
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(json, TestShop.CreateContext());

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expectedJson), result), result?.ToJsonString());
    }

    [Fact]
    public void EvaluateJson_RootArray_EvaluatesEachElement()
    {
        string json =
            """
            [
                "${{ order.id }}",
                "Order for ${{ customer.name }}",
                "${{ order.items.map(item => item.sku) }}",
                "${{ order.items.filter(item => item.price > 100) }}",
                "support@example.com",
                3,
                {
                    "firstPrice": "${{ order.items[0].price }}"
                }
            ]
            """;
        string expectedJson =
            """
            [
                12345678901234567890,
                "Order for Ana",
                [
                    "PEN-01",
                    "NB-02"
                ],
                [],
                "support@example.com",
                3,
                {
                    "firstPrice": 10.10
                }
            ]
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(json, TestShop.CreateContext());

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expectedJson), result), result?.ToJsonString());
    }

    [Fact]
    public void EvaluateString_ContextFromJsonObject_ReadsEachPropertyByName()
    {
        JsonObject order = JsonNode.Parse(
            """
            {
                "id": 12345678901234567890,
                "items": [
                    {
                        "sku": "PEN-01"
                    }
                ]
            }
            """)!.AsObject();
        ExpressionContext context = new(order);

        JsonNode? result = TestEvaluator.EvaluateString("${{ id }}: ${{ items[0].sku }}", context: context);

        Assert.Equal("12345678901234567890: PEN-01", result?.GetValue<string>());
    }

    [Fact]
    public void EvaluateJson_QuoteInContextData_StaysInsideItsValue()
    {
        const string name = "Ana\", \"vip\": \"yes";
        string json =
            """
            {
                "greeting": "Hi ${{ name }}",
                "name": "${{ name }}"
            }
            """;
        ExpressionContext context = new ExpressionContext().WithData("name", name);
        JsonObject expected = new()
        {
            ["greeting"] = "Hi " + name,
            ["name"] = name,
        };

        JsonNode? result = TestEvaluator.EvaluateJson(json, context);

        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(result!.ToJsonString())), result.ToJsonString());
    }
}
