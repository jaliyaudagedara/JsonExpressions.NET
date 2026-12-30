using System.Text.Json.Nodes;
using Acornima;
using Jint.Runtime;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class FunctionTests
{
    private const string RoundMoney = "value => Math.round(value * 100) / 100";

    private const string Subtotal =
        "items => roundMoney(items.reduce((sum, item) => sum + item.price * item.quantity, 0))";

    [Theory]
    [InlineData("value => value * 2")]
    [InlineData("function (value) { return value * 2; }")]
    [InlineData("function anyName(value) { return value * 2; }")]
    [InlineData("async value => value * 2")]
    [InlineData("// Doubles\nvalue => value * 2 // a number")]
    public void Evaluate_FunctionText_IsCallableByItsName(string text)
    {
        TestCode code = new TestCode().WithFunctions("double", text);

        JsonNode? result = TestEvaluator.EvaluateString("${{ double(21) }}", code.BuildLanguage());

        Assert.Equal("42", result?.ToJsonString());
    }

    [Theory]
    [InlineData("roundMoney(order.items[0].price)", "10.1")]
    [InlineData("roundMoney(order.items[0].price * 0.15)", "1.52")]
    [InlineData("lineTotal(order.items[0], taxRate)", "23.23")]
    [InlineData("lineTotal(order.items[0])", "null")]
    public void Evaluate_FunctionCallsAnotherFunction_GivesItsResult(string expression, string expectedJson)
    {
        const string lineTotal =
            """
            (item, taxRate) => {
                const net = item.price * item.quantity;
                return roundMoney(net * (1 + taxRate));
            }
            """;
        TestCode code = new TestCode()
            .WithFunctions("roundMoney", RoundMoney)
            .WithFunctions("lineTotal", lineTotal);

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            code.BuildLanguage(),
            TestShop.CreateContext().WithNode("taxRate", 0.15));

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    [Fact]
    public void Evaluate_FunctionsCallingEachOther_Work()
    {
        TestCode code = new TestCode()
            .WithFunctions("isEven", "n => n === 0 ? true : isOdd(n - 1)")
            .WithFunctions("isOdd", "n => n === 0 ? false : isEven(n - 1)");

        JsonNode? result = TestEvaluator.EvaluateString("${{ [isEven(4), isOdd(4)] }}", code.BuildLanguage());

        Assert.Equal("[true,false]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionReadsAVariable_SeesItsValue()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ itemCount() }}",
            new TestCode().WithFunctions("itemCount", "() => order.items.length").BuildLanguage(),
            TestShop.CreateContext());

        Assert.Equal("2", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionKeepsState_NextExpressionStartsAgain()
    {
        string json =
            """
            [
                "${{ next(); next() }}",
                "${{ next() }}"
            ]
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(
            json,
            new ExpressionContext(),
            new TestCode().WithFunctions("next", "(() => { let calls = 0; return () => ++calls; })()").BuildLanguage());

        Assert.Equal("[2,1]", result?.ToJsonString());
    }

    [Theory]
    [InlineData("function roundMoney(value) { return 0; }")]
    [InlineData("var roundMoney = value => 0;")]
    [InlineData("let roundMoney = value => 0;")]
    [InlineData("const roundMoney = value => 0;")]
    public void EvaluateJson_ExpressionDeclaresFunctionName_ReplacesItForThatExpressionOnly(string declaration)
    {
        JsonArray document =
        [
            "${{ " + declaration + " [roundMoney(1), subtotal(order.items)] }}",
            "${{ [roundMoney(1), subtotal(order.items)] }}",
        ];
        TestCode code = new TestCode()
            .WithFunctions("roundMoney", RoundMoney)
            .WithFunctions("subtotal", Subtotal);

        JsonNode? result = TestEvaluator.EvaluateJson(
            document.ToJsonString(),
            TestShop.CreateContext(),
            code.BuildLanguage());

        Assert.Equal("[[0,0],[1,24.7]]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionNotCalled_SaysToCallIt()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ today }}",
            new TestCode().WithFunctions("today", "() => 'Friday'").BuildLanguage());

        InvalidOperationException failure = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal(
            "The result is a function, which cannot be written as JSON. Add () to call it.",
            failure.Message);
    }

    [Fact]
    public void Evaluate_ErrorInsideCalledFunction_IsReportedLikeAnExpressionError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ fail() }}",
            new TestCode().WithFunctions("fail", "() => { throw new RangeError('Out of range.'); }").BuildLanguage());

        Assert.IsType<JavaScriptException>(exception.InnerException);
        Assert.Equal("Out of range.", exception.InnerException?.Message);
    }

    // A function is created when the language is built, where there are no variables and no other functions yet.
    [Theory]
    [InlineData("(() => { throw new TypeError('Not ready.'); })()", "Not ready.")]
    [InlineData("(() => order)()", "order is not defined")]
    [InlineData("subtotal", "subtotal is not defined")]
    public void Build_FunctionTextFailsWhileItIsCreated_ThrowsNamingTheFunction(string text, string expectedMessage)
    {
        TestCode code = new TestCode()
            .WithFunctions("roundMoney", text)
            .WithFunctions("subtotal", Subtotal);

        Exception cause = TestEvaluator.BuildExpectingRefusedFunction(code, "roundMoney");

        Assert.Equal(expectedMessage, Assert.IsType<JavaScriptException>(cause).Message);
    }

    // The language puts brackets around the text to parse it. The position is still one in the text as it was given:
    // the end of the text when a bracket is not closed, and the bracket when there is one too many.
    [Theory]
    [InlineData("value => value;", "Unexpected token ';'", "1:15")]
    [InlineData("value =>\n value;", "Unexpected token ';'", "2:7")]
    [InlineData("value => {", "Unexpected end of input", "1:11")]
    [InlineData("value => Math.round(value", "Unexpected end of input", "1:26")]
    [InlineData("value => (value // comment", "Unexpected end of input", "1:27")]
    [InlineData("value =>\n  Math.round(\n    value", "Unexpected end of input", "3:10")]
    [InlineData("value => value)", "Unexpected token ')'", "1:15")]
    [InlineData("value => value) // comment", "Unexpected token ')'", "1:15")]
    [InlineData("value =>\n  value\n)", "Unexpected token ')'", "3:1")]
    public void Build_FunctionSyntaxError_GivesThePositionInItsOwnText(
        string text,
        string expectedDescription,
        string expectedPosition)
    {
        Exception cause = BuildExpectingRefusedFunction(text);

        Assert.Equal(
            $"{expectedDescription} ({expectedPosition})",
            Assert.IsType<SyntaxErrorException>(cause).Message);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("undefined")]
    [InlineData("({ secret: 1 })")]
    public void Build_FunctionTextGivesOtherValue_ThrowsNamingTheFunction(string text)
    {
        Exception cause = BuildExpectingRefusedFunction(text);

        Assert.Equal(
            "The text does not give a function.",
            Assert.IsType<InvalidOperationException>(cause).Message);
    }

    [Theory]
    [InlineData("undefined")]
    [InlineData("__proto__")]
    [InlineData("class")]
    public void Build_FunctionNameReservedInJavaScript_ThrowsNamingTheFunction(string name)
    {
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => new TestCode().WithFunctions(name, "() => 1").BuildLanguage());

        Assert.Equal(TestEvaluator.RefusedFunction(name), failure.Message);
        Assert.Equal(
            $"The name '{name}' is reserved in JavaScript.",
            Assert.IsType<ArgumentException>(failure.InnerException).Message);
    }

    // More levels than Jint allows, on a stack that is large enough for them, so the text is at fault. Without the
    // refusal, the language would be created and every call of the function would fail.
    [Fact]
    public void Build_FunctionTextNestedTooDeeply_ThrowsNamingTheFunction()
    {
        TestCode code = new TestCode().WithFunctions(
            "roundMoney",
            TestEvaluator.NestedFunction(TestEvaluator.DeepestNesting + 1));

        Exception? exception = Workers.RunWithStack(
            TestEvaluator.LargeStack,
            () => _ = code.BuildLanguage());

        InvalidOperationException failure = Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(TestEvaluator.RefusedFunction("roundMoney"), failure.Message);
        Assert.Contains("nest", failure.InnerException?.Message, StringComparison.OrdinalIgnoreCase);
    }

    // A function that the language accepts can be called, also at the deepest level.
    [Fact]
    public void Evaluate_FunctionTextNestedAtTheDeepestLevel_CanBeCalled()
    {
        TestCode code = new TestCode().WithFunctions("isSet", TestEvaluator.NestedFunction(TestEvaluator.DeepestNesting));
        JsonNode? result = null;

        Exception? unexpected = Workers.RunWithStack(
            TestEvaluator.LargeStack,
            () => result = TestEvaluator.EvaluateString("${{ isSet(true) }}", code.BuildLanguage()));

        Assert.Null(unexpected);
        Assert.True(result?.GetValue<bool>());
    }

    // The text is parsed once, by the language. An expression only creates the function from what was parsed.
    [Fact]
    public void Evaluate_FunctionOfTheLanguage_IsNotParsedAgain()
    {
        TestCode code = new TestCode()
            .WithFunctions("double", "value => value * 2".PadRight(TestEvaluator.LongTextLength));
        JsonExpressionEvaluator evaluator = new(code.BuildLanguage());
        ExpressionContext context = new();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        evaluator.EvaluateString("${{ double(21) }}", context, cancellationToken);
        JsonNode? result = null;

        long allocated = TestEvaluator.MeasureAllocation(
            () => result = evaluator.EvaluateString("${{ double(21) }}", context, cancellationToken));

        Assert.Equal("42", result?.ToJsonString());
        Assert.True(allocated < TestEvaluator.LongTextLength, $"Allocated {allocated} bytes.");
    }

    // The function 'roundMoney' has the text.
    private static Exception BuildExpectingRefusedFunction(string text)
    {
        TestCode code = new TestCode().WithFunctions("roundMoney", text);

        return TestEvaluator.BuildExpectingRefusedFunction(code, "roundMoney");
    }
}
