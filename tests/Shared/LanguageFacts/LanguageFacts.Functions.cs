using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    private LanguageCode<TLibrary> ShopFunctions => NoCode
        .WithFunctions("answer", Texts.Answer)
        .WithFunctions("twice", Texts.Twice)
        .WithFunctions("add", Texts.Add)
        .WithFunctions("fourTimes", Texts.FourTimes)
        .WithFunctions("nameOf", Texts.NameOf)
        .WithFunctions("countOf", Texts.CountOf);

    [Theory]
    [InlineData("answer()", "42")]
    [InlineData("twice(21)", "42")]
    [InlineData("add(40, 2)", "42")]
    [InlineData("fourTimes(2)", "8")]
    [InlineData("twice(order.items[0].quantity)", "4")]
    [InlineData("add(order.items[0].quantity, order.items[1].quantity)", "3")]
    [InlineData("nameOf(order.items[0])", "\"pen\"")]
    [InlineData("nameOf(customer)", "\"John Doe\"")]
    [InlineData("countOf(order.items)", "2")]
    [InlineData("add(\"a\", \"b\")", "\"ab\"")]
    [InlineData("add(twice(answer()), countOf(order.items))", "86")]
    [InlineData("twice(2) > 3 ? nameOf(customer) : \"no\"", "\"John Doe\"")]
    public void Evaluate_Function_IsCalledByItsName(string expression, string expectedJson)
    {
        Assert.Equal(expectedJson, Evaluate(expression, TestShop.CreateContext(), ShopFunctions));
    }

    // Inside the function the name is its parameter, and outside it the variable.
    [Fact]
    public void Evaluate_FunctionParameterNamedLikeAVariable_IsTheParameterInsideTheFunction()
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("value", 3);

        Assert.Equal(
            "23",
            Evaluate(
                "twice(10) + value",
                expressionContext,
                NoCode
                    .WithFunctions("twice", Texts.Twice)));
    }

    [Fact]
    public void EvaluateJson_FunctionsUsedBySeveralMarkers_GiveEachResult()
    {
        string json =
            """
            {
                "lines": [
                    "${{ twice(order.items[0].quantity) }}",
                    {
                        "count": "${{ countOf(order.items) }}"
                    }
                ],
                "text": "${{ nameOf(customer) }} has ${{ fourTimes(countOf(order.items)) }}"
            }
            """;
        string expectedJson =
            """
            {
                "lines": [
                    4,
                    {
                        "count": 2
                    }
                ],
                "text": "John Doe has 8"
            }
            """;

        JsonNode? result = EvaluateJson(json, TestShop.CreateContext(), ShopFunctions);

        Assert.Equal(JsonNode.Parse(expectedJson)!.ToJsonString(), result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionThatNoExpressionCalls_MakesNoDifference()
    {
        Assert.Equal("\"John Doe\"", Evaluate("customer.name", TestShop.CreateContext(), ShopFunctions));
    }

    [Fact]
    public void Evaluate_CallOfAFunctionThatDoesNotExist_Throws()
    {
        JsonExpressionException exception = EvaluateExpectingFailure("missing(1)", TestShop.CreateContext());

        Assert.Equal("missing(1)", exception.Expression);
    }

    // A function is not a value of JSON, and null is for a missing value.
    [Theory]
    [InlineData("${{ answer }}")]
    [InlineData("Answer: ${{ answer }}")]
    public void EvaluateString_FunctionNotCalled_Throws(string value)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateString(value, languageCode: ShopFunctions));

        InvalidOperationException failure = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains(
            "a function, which cannot be written as JSON. Add () to call it.",
            failure.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void Build_FunctionWithoutText_ThrowsNamingTheFunction(string text)
    {
        Exception cause = BuildExpectingRefused(
            SharedFacts.FunctionKind,
            "answer",
            NoCode
                .WithFunctions("answer", text));

        Assert.Equal("The function has no text.", Assert.IsType<ArgumentException>(cause).Message);
    }
}
