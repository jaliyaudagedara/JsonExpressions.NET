using System.Text.Json.Nodes;
using Acornima;
using Jint;
using Jint.Runtime;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class FunctionTests
{
    private const string RoundMoney = "value => Math.round(value * 100) / 100";

    private const string Subtotal =
        "items => roundMoney(items.reduce((sum, item) => sum + item.price * item.quantity, 0))";

    [Theory]
    [InlineData("function (value) { return value * 2; }")]
    [InlineData("// Doubles\nvalue => value * 2 // a number")]
    public void Evaluate_FunctionText_IsCallableByItsName(string text)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("double", text);

        JsonNode? result = TestEvaluator.EvaluateString("${{ double(21) }}", testCode.BuildLanguage());

        Assert.Equal("42", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionReadsAVariable_SeesItsValue()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ itemCount() }}",
            new TestCode()
                .WithFunctions("itemCount", "() => order.items.length")
                .BuildLanguage(),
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
            new TestCode()
                .WithFunctions("next", "(() => { let calls = 0; return () => ++calls; })()")
                .BuildLanguage());

        Assert.Equal("[2,1]", result?.ToJsonString());
    }

    [Theory]
    [InlineData("function roundMoney(value) { return 0; }")]
    [InlineData("let roundMoney = value => 0;")]
    public void EvaluateJson_ExpressionDeclaresFunctionName_ReplacesItForThatExpressionOnly(string declaration)
    {
        JsonArray document =
        [
            "${{ " + declaration + " [roundMoney(1), subtotal(order.items)] }}",
            "${{ [roundMoney(1), subtotal(order.items)] }}",
        ];
        TestCode testCode = new TestCode()
            .WithFunctions("roundMoney", RoundMoney)
            .WithFunctions("subtotal", Subtotal);

        JsonNode? result = TestEvaluator.EvaluateJson(
            document.ToJsonString(),
            TestShop.CreateContext(),
            testCode.BuildLanguage());

        Assert.Equal("[[0,0],[1,24.7]]", result?.ToJsonString());
    }

    // A function is created when the language is built, where there are no variables and no other functions yet.
    [Theory]
    [InlineData("(() => { throw new TypeError('Not ready.'); })()")]
    [InlineData("subtotal")]
    public void Build_FunctionTextFailsWhileItIsCreated_ThrowsNamingTheFunction(string text)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("roundMoney", text)
            .WithFunctions("subtotal", Subtotal);

        Exception cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "roundMoney");

        Assert.IsType<JavaScriptException>(cause);
    }

    // The language puts brackets around the text to parse it. The position is still one in the text as it was given:
    // the end of the text when a bracket is not closed, and the bracket when there is one too many.
    [Theory]
    [InlineData("value => value;", "1:15")]
    [InlineData("value =>\n  Math.round(\n    value", "3:10")]
    [InlineData("value => value)", "1:15")]
    [InlineData("value =>\n  value\n)", "3:1")]
    public void Build_FunctionSyntaxError_GivesThePositionInItsOwnText(string text, string expectedPosition)
    {
        Exception cause = BuildExpectingRefusedFunction(text);

        Assert.EndsWith(
            $" ({expectedPosition})",
            Assert.IsType<SyntaxErrorException>(cause).Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("({ secret: 1 })")]
    public void Build_FunctionTextGivesOtherValue_ThrowsNamingTheFunction(string text)
    {
        Exception cause = BuildExpectingRefusedFunction(text);

        Assert.Equal(
            "The text does not give a function.",
            Assert.IsType<InvalidOperationException>(cause).Message);
    }

    [Fact]
    public void Build_FunctionNameReservedInJavaScript_ThrowsNamingTheFunction()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("class", "() => 1");

        Exception cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "class");

        Assert.Equal(
            "The name 'class' is reserved in JavaScript.",
            Assert.IsType<ArgumentException>(cause).Message);
    }

    // More levels than Jint allows, on a stack that is large enough for them, so the text is at fault. Without the
    // refusal, the language would be created and every call of the function would fail.
    [Fact]
    public void Build_FunctionTextNestedTooDeeply_ThrowsNamingTheFunction()
    {
        TestCode testCode = new TestCode()
            .WithFunctions(
                "roundMoney",
                TestEvaluator.NestedFunction(TestEvaluator.DeepestNesting + 1));

        Exception? cause = null;

        Exception? unexpected = Workers.RunWithStack(
            TestEvaluator.LargeStack,
            () => cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "roundMoney"));

        Assert.Null(unexpected);
        Assert.IsType<ScriptPreparationException>(cause);
    }

    // A function that the language accepts can be called, also at the deepest level.
    [Fact]
    public void Evaluate_FunctionTextNestedAtTheDeepestLevel_CanBeCalled()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("isSet", TestEvaluator.NestedFunction(TestEvaluator.DeepestNesting));
        JsonNode? result = null;

        Exception? unexpected = Workers.RunWithStack(
            TestEvaluator.LargeStack,
            () => result = TestEvaluator.EvaluateString("${{ isSet(true) }}", testCode.BuildLanguage()));

        Assert.Null(unexpected);
        Assert.True(result?.GetValue<bool>());
    }

    // The text is parsed once, by the language. An expression only creates the function from what was parsed.
    [Fact]
    public void Evaluate_FunctionOfTheLanguage_IsNotParsedAgain()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("double", "value => value * 2".PadRight(TestEvaluator.LongTextLength));
        JsonExpressionEvaluator evaluator = new(testCode.BuildLanguage());
        ExpressionContext expressionContext = new();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        evaluator.EvaluateString("${{ double(21) }}", expressionContext, cancellationToken);
        JsonNode? result = null;

        long allocated = TestEvaluator.MeasureAllocation(
            () => result = evaluator.EvaluateString("${{ double(21) }}", expressionContext, cancellationToken));

        Assert.Equal("42", result?.ToJsonString());
        Assert.True(allocated < TestEvaluator.LongTextLength, $"Allocated {allocated} bytes.");
    }

    // The function 'roundMoney' has the text.
    private static Exception BuildExpectingRefusedFunction(string text)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("roundMoney", text);

        return TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "roundMoney");
    }
}
