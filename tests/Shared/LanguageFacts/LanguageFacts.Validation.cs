using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    private static IEnumerable<string> ShopNames => TestShop.CreateContext().Variables.Keys;

    [Theory]
    [InlineData("customer.name")]
    [InlineData("twice(order.items[0].quantity)")]
    [InlineData("shop.twice(order.items[0].quantity)")]
    public void ValidateString_ExpressionThatWorks_GivesNoError(string expression)
    {
        Assert.Empty(Validate(expression, ShopNames, WithShop().WithFunctions("twice", Texts.Twice)));
    }

    // It fails when it runs, so this also shows that it does not run.
    [Fact]
    public void ValidateString_FieldOfAMissingValue_GivesNoError()
    {
        Assert.Empty(Validate("order.missing.id", ShopNames));
    }

    [Theory]
    [InlineData("order.")]
    [InlineData("order.id +")]
    [InlineData("(order.id")]
    [InlineData("order.id +\n\n  )")]
    public void ValidateString_ExpressionThatIsBroken_GivesTheErrorOfEvaluate(string expression)
    {
        JsonExpressionException exception = EvaluateExpectingFailure(expression, TestShop.CreateContext());

        AssertSameError(exception, Assert.Single(Validate(expression, ShopNames)));
    }

    [Fact]
    public void ValidateJson_SeveralBrokenExpressions_GivesThemInDocumentOrder()
    {
        string json =
            """
            {
                "id": "Order ${{ order. }} of ${{ customer.name }} and ${{ (order.id }}",
                "items": [
                    "${{ order.items[0].name }}",
                    "${{ }}",
                    "${{ order.items[ }}"
                ],
                "total": "${{
                    order.id +
                }}"
            }
            """;

        IReadOnlyList<JsonExpressionError> errors = CreateEvaluator().ValidateJson(json, ShopNames, TestToken);

        Assert.Equal(
            [
                ("$.id", "order."),
                ("$.id", "(order.id"),
                ("$.items[1]", "${{ }}"),
                ("$.items[2]", "order.items["),
                ("$.total", "order.id +"),
            ],
            errors.Select(error => (error.Path, error.Expression)));
    }

    // The context of an evaluation can't have such a variable either.
    [Theory]
    [InlineData("twice")]
    [InlineData("shop")]
    public void ValidateString_VariableWithTheNameOfAFunctionOrLibrary_IsAnErrorOfEachExpression(string name)
    {
        LanguageCode<TLibrary> code = WithShop().WithFunctions("twice", Texts.Twice);
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => Evaluate("1", new ExpressionContext().WithNode(name, 1), code));

        IReadOnlyList<JsonExpressionError> errors = CreateEvaluator(code).ValidateString(
            "${{ 1 }}${{ 2 }}",
            [name],
            TestToken);

        Assert.Equal(["1", "2"], errors.Select(error => error.Expression));
        AssertSameError(exception, errors[0]);
    }

    [Fact]
    public void Validate_NullExpressionOrNames_ThrowsArgumentNullException()
    {
        IExpressionLanguage language = Build(NoCode);

        Assert.Throws<ArgumentNullException>(() => language.Validate(null!, new HashSet<string>(), TestToken));
        Assert.Throws<ArgumentNullException>(() => language.Validate("1", null!, TestToken));
    }

    [Fact]
    public void Validate_TokenAlreadyCancelled_ThrowsOperationCanceledException()
    {
        IExpressionLanguage language = Build(NoCode);
        JsonExpressionEvaluator evaluator = new(language);
        CancellationToken cancelled = new(canceled: true);

        Assert.ThrowsAny<OperationCanceledException>(() => language.Validate("1", new HashSet<string>(), cancelled));
        Assert.ThrowsAny<OperationCanceledException>(() => evaluator.ValidateString("${{ 1 }}", [], cancelled));
    }

    [Fact]
    public void ValidateString_ErrorWrittenAsJson_HasTheReasonAndNotTheException()
    {
        IReadOnlyList<JsonExpressionError> errors = Validate("(order.id", ShopNames);
        JsonArray expected =
        [
            new JsonObject
            {
                ["Message"] = errors[0].Exception?.Message,
                ["Path"] = "$",
                ["Expression"] = "(order.id",
                ["Language"] = DisplayName,
            },
        ];

        Assert.Equal(expected.ToJsonString(), JsonSerializer.Serialize(errors));
    }

    private static void AssertSameError(JsonExpressionException expected, JsonExpressionError actual)
    {
        Assert.Equal(expected.InnerException?.Message, actual.Message);
        Assert.Equal(expected.Path, actual.Path);
        Assert.Equal(expected.Expression, actual.Expression);
        Assert.Equal(expected.Language, actual.Language);
        Assert.Equal(expected.InnerException?.Message, actual.Exception?.Message);
    }

    // Validates one expression, written without its marker.
    private IReadOnlyList<JsonExpressionError> Validate(
        string expression,
        IEnumerable<string> variableNames,
        LanguageCode<TLibrary>? code = null)
    {
        return CreateEvaluator(code).ValidateString("${{ " + expression + " }}", variableNames, TestToken);
    }
}
