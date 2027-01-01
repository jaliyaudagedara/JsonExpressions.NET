using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    [Theory]
    [InlineData("\"pen\"")]
    [InlineData("\"\"")]
    [InlineData("\"it's \\\"quoted\\\" \\u00e9 \\ud83d\\ude00\"")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("null")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("2")]
    [InlineData("10.10")]
    [InlineData("4.50")]
    [InlineData("-0.5")]
    [InlineData("9007199254740993")]
    [InlineData("12345678901234567890")]
    [InlineData("0.1234567890123456789012345678901234567890")]
    [InlineData("1E5")]
    [InlineData("1e400")]
    [InlineData("-0")]
    [InlineData("1.0")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""[1,"a",null,true,[10.10],{"b":false}]""")]
    [InlineData("""{"a":{"b":[1.50,{"c":null}]},"d":"e"}""")]
    public void Evaluate_VariableOfEachJsonKind_IsGivenBackUnchanged(string json)
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithJson("value", json);

        Assert.Equal(JsonNode.Parse(json)?.ToJsonString() ?? "null", Evaluate("value", expressionContext));
    }

    [Theory]
    [InlineData("order.id", "12345678901234567890")]
    [InlineData("order.items[0].price", "10.10")]
    [InlineData("order.items[1].price", "4.50")]
    [InlineData("order.items[0].quantity", "2")]
    [InlineData("store.shippingFee", "6.00")]
    [InlineData("customer.name", "\"John Doe\"")]
    [InlineData("order.items[1]", """{"sku":"NB-02","name":"notebook","price":4.50,"quantity":1}""")]
    [InlineData(
        "order.items",
        """[{"sku":"PEN-01","name":"pen","price":10.10,"quantity":2},{"sku":"NB-02","name":"notebook","price":4.50,"quantity":1}]""")]
    [InlineData("customer", """{"name":"John Doe","email":"john.doe@example.com","storeCredit":"42.5"}""")]
    [InlineData("order.items[0].quantity + 1", "3")]
    [InlineData("order.items[0].quantity * order.items[1].quantity", "2")]
    [InlineData("order.items[0].quantity > order.items[1].quantity", "true")]
    [InlineData("store.freeShippingOver > order.items[0].price", "true")]
    [InlineData("order.items[0].sku == \"PEN-01\"", "true")]
    [InlineData("customer.name == \"Jane Doe\" ? \"yes\" : \"no\"", "\"no\"")]
    [InlineData("customer.name + \"!\"", "\"John Doe!\"")]
    [InlineData("customer.name + order.items[0].quantity", "\"John Doe2\"")]
    [InlineData("order[\"id\"]", "12345678901234567890")]
    [InlineData("order.items[0][\"sku\"]", "\"PEN-01\"")]
    [InlineData("order.giftOptions", "\"{\\u0022wrap\\u0022:\\u0022paper\\u0022,\\u0022fee\\u0022:2}\"")]
    [InlineData("\"text\"", "\"text\"")]
    [InlineData("1 + 2", "3")]
    [InlineData("true", "true")]
    [InlineData("null", "null")]
    public void Evaluate_ShopExpression_GivesItsJson(string expression, string expectedJson)
    {
        Assert.Equal(expectedJson, Evaluate(expression, TestShop.CreateContext()));
    }

    [Theory]
    [InlineData("customer.phone", "null")]
    [InlineData("customer.phone == null", "true")]
    [InlineData("order.note", "null")]
    [InlineData("order.note == null", "true")]
    [InlineData("order.id == null", "false")]
    [InlineData("customer.phone ?? \"none\"", "\"none\"")]
    [InlineData("customer.phone?.number", "null")]
    [InlineData("order.missing?.id", "null")]
    [InlineData("nothing", "null")]
    [InlineData("nothing?.id", "null")]
    [InlineData("nothing == null", "true")]
    public void Evaluate_MissingOrNullValue_IsNull(string expression, string expectedJson)
    {
        JsonNode? order = JsonNode.Parse(
            """
            {
                "id": 1,
                "note": null
            }
            """);
        JsonNode? customer = JsonNode.Parse(
            """
            {
                "name": "John Doe"
            }
            """);
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", order)
            .WithNode("customer", customer)
            .WithString("nothing", null);

        Assert.Equal(expectedJson, Evaluate(expression, expressionContext));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("order.missing.id")]
    public void Evaluate_NameThatIsNotAVariableOrFieldOfAMissingValue_Throws(string expression)
    {
        JsonExpressionException exception = EvaluateExpectingFailure(expression, TestShop.CreateContext());

        Assert.Equal("$", exception.Path);
        Assert.Equal(expression, exception.Expression);
        Assert.NotNull(exception.InnerException);
    }

    [Theory]
    [InlineData("_")]
    [InlineData("_1")]
    [InlineData("a")]
    [InlineData("Order")]
    [InlineData("order_id")]
    [InlineData("orderId2")]
    public void Evaluate_ValidName_ReadsTheVariable(string name)
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithString(name, "pen");

        Assert.Equal("\"pen\"", Evaluate(name, expressionContext));
    }

    [Fact]
    public void Evaluate_NamesThatDifferOnlyInCase_AreTwoValues()
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithString("order", "lower")
            .WithString("Order", "upper");

        Assert.Equal("\"lower upper\"", Evaluate("order + \" \" + Order", expressionContext));
    }

    [Fact]
    public void Evaluate_ValueThatWrapsADotNetDecimal_KeepsItsText()
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("price", JsonValue.Create(10.10m));

        Assert.Equal("10.10", Evaluate("price", expressionContext));
    }

    [Fact]
    public void Evaluate_VariableThatIsNotRead_CanBeBroken()
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("total", new JsonArray(double.NaN));

        Assert.Equal("2", Evaluate("1 + 1", expressionContext));
    }

    [Theory]
    [InlineData("data.amount")]
    [InlineData("data")]
    public void Evaluate_VariableWithADuplicatePropertyName_Throws(string expression)
    {
        JsonNode? data = JsonNode.Parse(
            """
            {
                "amount": 1,
                "amount": 2
            }
            """);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => Evaluate(
                expression,
                new ExpressionContext()
                    .WithNode("data", data)));

        Assert.Contains("amount", exception.InnerException?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_Variable_IsNotChangedAndTheResultIsANewNode()
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        JsonExpressionEvaluator evaluator = CreateEvaluator();

        JsonNode? first = evaluator.EvaluateString("${{ order }}", expressionContext, TestToken);
        first!["items"]!.AsArray().Clear();
        JsonNode? second = evaluator.EvaluateString("${{ order }}", expressionContext, TestToken);

        Assert.NotSame(expressionContext.Variables["order"], first);
        Assert.NotSame(first, second);
        Assert.True(JsonNode.DeepEquals(
            TestShop.CreateContext().Variables["order"],
            expressionContext.Variables["order"]));
        Assert.True(JsonNode.DeepEquals(TestShop.CreateContext().Variables["order"], second));
    }
}
