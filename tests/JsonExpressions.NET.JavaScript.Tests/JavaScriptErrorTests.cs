using System.Text.Json.Nodes;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class JavaScriptErrorTests
{
    private const string CustomerJson =
        """
        {
            "name": "Ana"
        }
        """;

    private const string TruncationMarker = "... (truncated)";

    private const int MaxTextLength = 1024;

    [Fact]
    public void Evaluate_TypeError_KeepsNameAndMessage()
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError("null[customer.name]");

        Assert.Equal("TypeError", javaScriptError.ErrorName);
        Assert.Equal("Cannot read properties of null (reading 'Ana')", javaScriptError.Message);
    }

    [Fact]
    public void Evaluate_JavaScriptError_DoesNotChainJintException()
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError("null[customer.name]");

        Assert.Null(javaScriptError.InnerException);
    }

    [Fact]
    public void Evaluate_ErrorWithCustomName_KeepsName()
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError(
            "class OrderError extends Error { constructor(message) { super(message); this.name = 'OrderError'; } } "
            + "throw new OrderError('The order is empty.')");

        Assert.Equal("OrderError", javaScriptError.ErrorName);
    }

    [Theory]
    [InlineData("throw 'The order is empty.'")]
    [InlineData("throw 42")]
    [InlineData("throw { name: 'TypeError', message: 'Not an Error object.' }")]
    public void Evaluate_ThrownValueNotAnError_HasNoErrorName(string expression)
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError(expression);

        Assert.Null(javaScriptError.ErrorName);
    }

    [Fact]
    public void Evaluate_ErrorNameGetterThrows_HasNoErrorName()
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError(
            "var e = new Error('m'); Object.defineProperty(e, 'name', { get() { throw 1; } }); throw e");

        Assert.Null(javaScriptError.ErrorName);
    }

    [Theory]
    [InlineData("throw new Error('x'.repeat(5000))")]
    [InlineData("throw 'x'.repeat(5000)")]
    public void Evaluate_LongMessage_IsTruncated(string expression)
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError(expression);

        Assert.Equal(new string('x', MaxTextLength) + TruncationMarker, javaScriptError.Message);
    }

    [Fact]
    public void Evaluate_PromiseRejectedWithLongMessage_IsTruncated()
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError(
            "Promise.reject(new TypeError('x'.repeat(5000)))");

        Assert.Equal(MaxTextLength + TruncationMarker.Length, javaScriptError.Message.Length);
    }

    // Jint's own exception would name the function once for every frame on the call stack.
    [Fact]
    public void Evaluate_RecursionThroughFunctionNamedFromData_KeepsDataOut()
    {
        JavaScriptErrorException javaScriptError = EvaluateExpectingJavaScriptError(
            "var n = customer.name.repeat(1000), o = { [n]: function () { return o[n](); } }; o[n]()");

        Assert.Equal("RangeError", javaScriptError.ErrorName);
        Assert.Null(javaScriptError.InnerException);
        Assert.DoesNotContain("Ana", javaScriptError.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_ThrownHugeString_KeepsExceptionTextSmall()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MemoryLimitBytes = TestEvaluator.MuchMemory,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ throw 'x'.repeat(3e7) }}",
            options);

        Assert.True(exception.ToString().Length < 100_000, $"ToString() is {exception.ToString().Length} long.");
    }

    private static JavaScriptErrorException EvaluateExpectingJavaScriptError(string expression)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            context: new ExpressionContext().WithData("customer", JsonNode.Parse(CustomerJson)));

        return Assert.IsType<JavaScriptErrorException>(exception.InnerException);
    }
}
