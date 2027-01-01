using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    [Fact]
    public void EvaluateJson_ExpressionFails_ThrowsWithPathExpressionAndLanguage()
    {
        string json =
            """
            {
                "orders": [
                    "text",
                    {
                        "id": "Order ${{ order.id }} of ${{ order.missing.id }}"
                    }
                ]
            }
            """;
        IExpressionLanguage language = Build(NoCode);
        JsonExpressionEvaluator evaluator = new(language);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(json, TestShop.CreateContext(), TestToken));

        Assert.Equal("$.orders[1].id", exception.Path);
        Assert.Equal("order.missing.id", exception.Expression);
        Assert.Equal(language.Name, exception.Language);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public void EvaluateJson_ExpressionOnSeveralLinesFails_ThrowsWithPathAndTheExpressionAsWritten()
    {
        string json =
            """
            {
                "name": "${{ customer.name }}",
                "id": "${{
                    order
                        .missing
                        .id
                }}"
            }
            """;

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateJson(json, TestShop.CreateContext()));

        Assert.Equal("$.id", exception.Path);
        Assert.Equal("order\n            .missing\n            .id", exception.Expression);
    }

    // The language counts lines and columns from the first character of the expression, not of the JSON text.
    [Fact]
    public void EvaluateJson_SyntaxErrorOnThirdLineOfExpression_NamesThatLine()
    {
        string json =
            """
            {
                "name": "${{ customer.name }}",
                "id": "${{
                    order.id +

                  )
                }}"
            }
            """;

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateJson(json, TestShop.CreateContext()));

        Assert.Equal("$.id", exception.Path);
        Assert.Contains("3:7", exception.InnerException?.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("order.")]
    [InlineData("order.id +")]
    [InlineData("(order.id")]
    public void Evaluate_ExpressionThatIsBroken_Throws(string expression)
    {
        JsonExpressionException exception = EvaluateExpectingFailure(expression, TestShop.CreateContext());

        Assert.Equal(expression, exception.Expression);
    }

    [Fact]
    public void Evaluate_WithoutTheEvaluator_GivesTheResult()
    {
        IExpressionLanguage language = Build(
            NoCode
                .WithFunctions("twice", Texts.Twice));

        JsonNode? result = language.Evaluate("twice(order.items[0].quantity)", TestShop.CreateContext(), TestToken);

        Assert.Equal("4", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_WithoutTheEvaluatorAndExpressionFails_ThrowsTheLanguagesOwnException()
    {
        IExpressionLanguage language = Build(NoCode);

        Exception exception = Assert.ThrowsAny<Exception>(
            () => language.Evaluate("order.missing.id", TestShop.CreateContext(), TestToken));

        Assert.IsNotType<JsonExpressionException>(exception);
    }

    [Fact]
    public void Evaluate_NullExpressionOrContext_ThrowsArgumentNullException()
    {
        IExpressionLanguage language = Build(NoCode);

        Assert.Throws<ArgumentNullException>(() => language.Evaluate(null!, new ExpressionContext(), TestToken));
        Assert.Throws<ArgumentNullException>(() => language.Evaluate("1", null!, TestToken));
    }

    [Fact]
    public void Evaluate_TokenAlreadyCancelled_ThrowsOperationCanceledException()
    {
        IExpressionLanguage language = Build(ShopFunctions);
        ExpressionContext expressionContext = TestShop.CreateContext();
        JsonExpressionEvaluator evaluator = new(language);
        CancellationToken cancelled = new(canceled: true);

        Assert.ThrowsAny<OperationCanceledException>(() => language.Evaluate("twice(1)", expressionContext, cancelled));
        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString("${{ twice(1) }}", expressionContext, cancelled));
    }
}
