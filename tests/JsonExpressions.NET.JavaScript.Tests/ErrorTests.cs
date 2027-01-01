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
    [InlineData("throw new Error('Out of stock')", typeof(JavaScriptException))]
    [InlineData("Promise.reject(new Error('Out of stock'))", typeof(PromiseRejectedException))]
    public void Evaluate_ExpressionFails_InnerExceptionIsWhatWasThrown(string expression, Type expectedType)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure("${{ " + expression + " }}");

        Assert.IsType(expectedType, exception.InnerException);
        Assert.Contains("Out of stock", exception.InnerException?.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_ErrorOnTheFirstLine_HasItsPositionInTheExpression()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure("${{ 1 + nope }}");

        JavaScriptException error = Assert.IsType<JavaScriptException>(exception.InnerException);
        Assert.Equal(Position.From(1, 4), error.Location.Start);
    }
}
