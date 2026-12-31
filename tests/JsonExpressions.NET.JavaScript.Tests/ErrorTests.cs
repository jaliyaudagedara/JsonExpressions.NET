using Acornima;
using Jint.Runtime;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class ErrorTests
{
    [Fact]
    public void Name_Always_IsJavaScript()
    {
        Assert.Equal("JavaScript", new JavaScriptExpressionLanguage().Name);
    }

    [Theory]
    [InlineData("throw new Error('Out of stock')", typeof(JavaScriptException), "Out of stock")]
    [InlineData("nope", typeof(JavaScriptException), "nope is not defined")]
    [InlineData("1 +\n  )", typeof(JavaScriptException), "Unexpected token ')' (<anonymous>:2:3)")]
    [InlineData(
        "let a = 1; let a = 2;",
        typeof(JavaScriptException),
        "Identifier 'a' has already been declared (<anonymous>:1:16)")]
    [InlineData(
        "false && /(/.test('a')",
        typeof(JavaScriptException),
        "Invalid regular expression: /(/: Unterminated group (<anonymous>:1:12)")]
    [InlineData(
        "Promise.reject(new Error('Out of stock'))",
        typeof(PromiseRejectedException),
        "Promise was rejected with value Error: Out of stock")]
    public void Evaluate_ExpressionFails_InnerExceptionIsWhatWasThrown(
        string expression,
        Type expectedType,
        string expectedMessage)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ " + expression + " }}");

        Assert.IsType(expectedType, exception.InnerException);
        Assert.Equal(expectedMessage, exception.InnerException?.Message);
    }

    [Fact]
    public void Evaluate_ErrorOnSecondLine_InnerExceptionHasItsLocation()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ 1 +\n  nope }}");

        JavaScriptException error = Assert.IsType<JavaScriptException>(exception.InnerException);
        Assert.Equal(Position.From(2, 2), error.Location.Start);
    }
}
