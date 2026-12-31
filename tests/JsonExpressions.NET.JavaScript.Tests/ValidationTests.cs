using Jint;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// What only JavaScript finds, or can't find, without running an expression.
/// </summary>
public sealed class ValidationTests
{
    [Fact]
    public void ValidateString_NameThatIsNotAVariable_GivesNoError()
    {
        Assert.Empty(Validate("missing"));
    }

    [Theory]
    [InlineData("let a = 1; let a = 2;")]
    [InlineData("/(/.test('a')")]
    [InlineData("false && /(/.test('a')")]
    public void ValidateString_MistakeThatTheParserFinds_GivesTheErrorOfEvaluate(string expression)
    {
        AssertErrorOfEvaluate(expression);
    }

    [Theory]
    [InlineData("return 1")]
    [InlineData("var package = 1; package")]
    [InlineData("010")]
    public void ValidateString_CodeThatRuns_GivesNoError(string expression)
    {
        TestEvaluator.EvaluateString("${{ " + expression + " }}");

        Assert.Empty(Validate(expression));
    }

    [Fact]
    public void ValidateString_StrictEngine_RefusesWhatOnlySloppyModeAllows()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Strict(),
        };

        AssertErrorOfEvaluate("var package = 1; package", options);
    }

    // Jint refuses the literal when it prepares code, and not when it runs code.
    [Fact]
    public void ValidateString_DeeplyNestedLiteralInAFunction_GivesNoError()
    {
        const int depth = 1_000;
        string literal = new string('[', depth) + new string(']', depth);
        string expression = $"function unused() {{ return {literal}; }} 1";

        Exception? exception = Workers.RunWithStack(
            TestEvaluator.LargeStack,
            () =>
            {
                Assert.Equal(1, TestEvaluator.EvaluateString("${{ " + expression + " }}")?.GetValue<int>());
                Assert.Empty(Validate(expression));
            });

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateString_TextNestedTooDeeply_GivesTheErrorOfEvaluate()
    {
        const int depth = 200_000;

        AssertErrorOfEvaluate(new string('[', depth) + new string(']', depth));
    }

    [Fact]
    public void ValidateString_ReservedVariableName_GivesTheErrorOfEvaluate()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ 1 }}",
            context: new ExpressionContext().WithNode("class", 1));

        JsonExpressionError error = Assert.Single(Validate("1", variableNames: ["class"]));

        Assert.Equal(exception.InnerException?.Message, error.Exception?.Message);
    }

    private static void AssertErrorOfEvaluate(string expression, JavaScriptExpressionLanguageOptions? options = null)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            options);

        JsonExpressionError error = Assert.Single(Validate(expression, options));

        Assert.Equal(exception.InnerException?.Message, error.Exception?.Message);
    }

    private static IReadOnlyList<JsonExpressionError> Validate(
        string expression,
        JavaScriptExpressionLanguageOptions? options = null,
        IEnumerable<string>? variableNames = null)
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));

        return evaluator.ValidateString(
            "${{ " + expression + " }}",
            variableNames ?? [],
            TestContext.Current.CancellationToken);
    }
}
