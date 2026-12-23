using System.Text.Json.Nodes;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class PromiseTests
{
    [Theory]
    [InlineData("${{ Promise.resolve(42) }}", "42")]
    [InlineData("${{ (async () => 7)() }}", "7")]
    public void Evaluate_FulfilledPromise_ReturnsItsValue(string template, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(template);

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_RejectedPromise_ThrowsJavaScriptError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ Promise.reject(new Error('no')) }}");

        Assert.Equal("Error", TestEvaluator.JavaScriptErrorName(exception));
    }

    // Jint words its own timeout like this, and it must not be mistaken for one.
    [Fact]
    public void Evaluate_PromiseRejectedWithTimeoutText_ThrowsJavaScriptError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ Promise.reject('Timeout of 00:00:02 reached') }}");

        Assert.IsType<JavaScriptErrorException>(exception.InnerException);
    }
}
