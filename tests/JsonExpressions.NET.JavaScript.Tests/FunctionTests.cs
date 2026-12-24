using System.Globalization;
using System.Text.Json.Nodes;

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
    public void Evaluate_FunctionSource_IsCallableByItsContextName(string source)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ double(21) }}", context: WithFunction("double", source));

        Assert.Equal("42", result?.ToJsonString());
    }

    [Fact]
    public void EvaluateNode_FunctionsUsedBySeveralMarkers_GiveEachResult()
    {
        ExpressionContext context = TestShop.CreateContext()
            .WithData("taxRate", 0.1)
            .WithFunction("roundMoney", RoundMoney)
            .WithFunction("subtotal", Subtotal)
            .WithFunction("addTax", "(value, rate) => roundMoney(value * (1 + rate))");
        JsonNode? document = JsonNode.Parse(
            """
            {
                "lines": [
                    "${{ roundMoney(1.239) }}",
                    {
                        "subtotal": "${{ subtotal(order.items) }}"
                    }
                ],
                "total": "Total: ${{ addTax(subtotal(order.items), taxRate) }}"
            }
            """);
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

        JsonNode? result = evaluator.EvaluateNode(document, context, TestContext.Current.CancellationToken);

        JsonNode? expected = JsonNode.Parse(
            """
            {
                "lines": [
                    1.24,
                    {
                        "subtotal": 24.7
                    }
                ],
                "total": "Total: 27.17"
            }
            """);
        Assert.Equal(expected?.ToJsonString(), result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionWithoutParameters_IsCalled()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ today() }}",
            context: WithFunction("today", "() => new Date().toISOString().slice(0, 10)"));

        Assert.True(DateOnly.TryParseExact(
            result?.GetValue<string>(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out _));
    }

    // The example in docs/javascript.md.
    [Theory]
    [InlineData("roundMoney(order.items[0].price)", "10.1")]
    [InlineData("roundMoney(order.items[0].price * 0.15)", "1.52")]
    [InlineData("lineTotal(order.items[0], taxRate)", "23.23")]
    [InlineData("lineTotal(order.items[0])", "null")]
    public void Evaluate_DocumentedFunctions_GiveDocumentedResults(string expression, string expectedJson)
    {
        ExpressionContext context = TestShop.CreateContext()
            .WithData("taxRate", 0.15)
            .WithFunction("roundMoney", RoundMoney)
            .WithFunction(
                "lineTotal",
                """
                (item, taxRate) => {
                    const net = item.price * item.quantity;
                    return roundMoney(net * (1 + taxRate));
                }
                """);

        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", context: context);

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Evaluate_FunctionsCallingEachOther_WorkInEitherOrder(bool isEvenFirst)
    {
        const string isEven = "n => n === 0 ? true : isOdd(n - 1)";
        const string isOdd = "n => n === 0 ? false : isEven(n - 1)";
        ExpressionContext context = isEvenFirst
            ? WithFunction("isEven", isEven).WithFunction("isOdd", isOdd)
            : WithFunction("isOdd", isOdd).WithFunction("isEven", isEven);

        JsonNode? result = TestEvaluator.EvaluateString("${{ [isEven(4), isOdd(4)] }}", context: context);

        Assert.Equal("[true,false]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionReadsData_SeesTheContext()
    {
        ExpressionContext context = TestShop.CreateContext().WithFunction("itemCount", "() => order.items.length");

        JsonNode? result = TestEvaluator.EvaluateString("${{ itemCount() }}", context: context);

        Assert.Equal("2", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionReadsMissingData_FailsLikeTheExpression()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ itemCount() }}",
            context: WithFunction("itemCount", "() => order.items.length"));

        Assert.Equal("ReferenceError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Fact]
    public void Evaluate_FunctionReturnsNumberFromData_KeepsSourceText()
    {
        ExpressionContext context = TestShop.CreateContext().WithFunction("firstPrice", "items => items[0].price");

        JsonNode? result = TestEvaluator.EvaluateString("${{ firstPrice(order.items) }}", context: context);

        Assert.Equal("10.10", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionReplacesJavaScriptGlobal_ResultIsStillConverted()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [JSON(), 1n] }}",
            context: WithFunction("JSON", "() => 'replaced'"));

        Assert.Equal("""["replaced",1]""", result?.ToJsonString());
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
            WithFunction("next", "(() => { let calls = 0; return () => ++calls; })()"));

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
        ExpressionContext context = TestShop.CreateContext()
            .WithFunction("roundMoney", RoundMoney)
            .WithFunction("subtotal", Subtotal);

        JsonNode? result = TestEvaluator.EvaluateJson(document.ToJsonString(), context);

        Assert.Equal("[[0,0],[1,24.7]]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_ConstantInitializedByFunctionOfTheSameName_ThrowsReferenceError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ const roundMoney = roundMoney(1); roundMoney }}",
            context: WithFunction("roundMoney", RoundMoney));

        Assert.Equal("ReferenceError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Theory]
    [InlineData("${{ today }}")]
    [InlineData("Today: ${{ today }}")]
    public void Evaluate_FunctionNotCalled_Throws(string template)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            template,
            context: WithFunction("today", "() => 'Friday'"));

        InvalidOperationException failure = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal(
            "The result is a function, which cannot be written as JSON. Add () to call it. If you meant a data field, "
            + "check that the field exists.",
            failure.Message);
    }

    [Fact]
    public void Evaluate_ErrorInsideCalledFunction_IsReportedLikeAnExpressionError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ fail() }}",
            context: WithFunction("fail", "() => { throw new RangeError('Out of range.'); }"));

        Assert.Equal("RangeError", TestEvaluator.JavaScriptErrorName(exception));
        Assert.Equal("Out of range.", exception.InnerException?.Message);
    }

    [Theory]
    [InlineData("value => {", "SyntaxError")]
    [InlineData("value => value;", "SyntaxError")]
    [InlineData("function first() {} function second() {}", "SyntaxError")]
    [InlineData("(() => { throw new TypeError('Not ready.'); })()", "TypeError")]
    public void Evaluate_FunctionSourceFails_ThrowsNamingTheFunction(string source, string expectedErrorName)
    {
        ArgumentException failure = EvaluateExpectingInvalidFunction(WithFunction("roundMoney", source));

        Assert.Equal("The context function 'roundMoney' cannot be given to JavaScript.", failure.Message);
        JavaScriptErrorException javaScriptError = Assert.IsType<JavaScriptErrorException>(failure.InnerException);
        Assert.Equal(expectedErrorName, javaScriptError.ErrorName);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("undefined")]
    [InlineData("({ secret: 1 })")]
    public void Evaluate_FunctionSourceGivesOtherValue_ThrowsNamingTheFunction(string source)
    {
        ArgumentException failure = EvaluateExpectingInvalidFunction(WithFunction("roundMoney", source));

        Assert.Equal("The source of the context function 'roundMoney' does not give a function.", failure.Message);
        Assert.Null(failure.InnerException);
    }

    // The context enumerates its functions in an order that differs between processes, so a source that could see the
    // functions before it would fail only sometimes. Several names make at least one of them come late.
    [Fact]
    public void Evaluate_FunctionSourceReadsAnotherFunctionOrData_AlwaysFails()
    {
        string[] names = ["a", "b", "c", "d", "e", "f", "g", "h"];

        Assert.All(names, name =>
        {
            AssertReferenceError(WithFunction("roundMoney", RoundMoney).WithFunction(name, "roundMoney"));
            AssertReferenceError(TestShop.CreateContext().WithFunction(name, "(() => order)()"));
        });
    }

    [Theory]
    [InlineData("undefined")]
    [InlineData("__proto__")]
    [InlineData("class")]
    public void Evaluate_FunctionNameReservedInJavaScript_ThrowsNamingTheFunction(string name)
    {
        ArgumentException failure = EvaluateExpectingInvalidFunction(WithFunction(name, "() => 1"));

        Assert.Equal(
            $"The context name '{name}' is reserved in JavaScript. Give the function another name.",
            failure.Message);
    }

    private static ExpressionContext WithFunction(string name, string source)
    {
        return new ExpressionContext().WithFunction(name, source);
    }

    // The expression calls no function: an invalid one fails every expression.
    private static ArgumentException EvaluateExpectingInvalidFunction(ExpressionContext context)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ 1 }}", context: context);

        return Assert.IsType<ArgumentException>(exception.InnerException);
    }

    private static void AssertReferenceError(ExpressionContext context)
    {
        ArgumentException failure = EvaluateExpectingInvalidFunction(context);

        JavaScriptErrorException javaScriptError = Assert.IsType<JavaScriptErrorException>(failure.InnerException);
        Assert.Equal("ReferenceError", javaScriptError.ErrorName);
    }
}
