using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// What the C# compiler finds without running an expression.
/// </summary>
public sealed class ValidationTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("missing", "CS0103")]
    [InlineData("order.items.Summ(item => item.price)", "CS1061")]
    [InlineData("int count = \"a\"; return count;", "CS0029")]
    [InlineData("return 1", "CS1002")]
    public void ValidateString_MistakeThatTheCompilerFinds_GivesTheErrorOfEvaluate(string expression, string expectedId)
    {
        ExpressionContext context = TestShop.CreateContext();
        InvalidOperationException expected =
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, context);

        JsonExpressionError error = Assert.Single(
            Validate(new CSharpExpressionLanguage(), expression, context.Variables.Keys));

        Assert.StartsWith(expectedId, error.Exception?.Message, StringComparison.Ordinal);
        Assert.Equal(expected.Message, error.Exception?.Message);
    }

    [Fact]
    public void Evaluate_AfterValidate_CompilesNothingNew()
    {
        CSharpExpressionLanguage language = new();
        ExpressionContext context = TestShop.CreateContext();

        Assert.Empty(Validate(language, "order.items[0].quantity + 1", ["unused", .. context.Variables.Keys]));
        Assert.Equal(1, language.CompileCount);

        Assert.Equal("3", TestEvaluator.Evaluate("order.items[0].quantity + 1", language, context));
        Assert.Equal(1, language.CompileCount);
    }

    [Fact]
    public void ValidateString_SameExpressionWithoutTheVariable_GivesAnError()
    {
        CSharpExpressionLanguage language = new();

        Assert.Empty(Validate(language, "order.id", ["order"]));
        Assert.Single(Validate(language, "order.id", []));
    }

    private static IReadOnlyList<JsonExpressionError> Validate(
        CSharpExpressionLanguage language,
        string expression,
        IEnumerable<string> variableNames)
    {
        return new JsonExpressionEvaluator(language).ValidateString(
            "${{ " + expression + " }}",
            variableNames,
            TestToken);
    }
}
