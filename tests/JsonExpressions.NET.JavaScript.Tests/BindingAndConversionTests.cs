using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class BindingAndConversionTests
{
    private const string DataJson =
        """
        {
            "a": {
                "b": 1
            },
            "items": [
                {
                    "n": 1
                },
                {
                    "n": 2
                }
            ],
            "s": "{\"v\": 1}"
        }
        """;

    private const string NumbersJson =
        """
        {
            "values": {
                "decimal": 10.10,
                "exponent": 1E2,
                "negativeZero": -0,
                "outsideDoubleRange": 1e400,
                "long": 0.1234567890123456789
            },
            "list": [
                {
                    "key": "decimal",
                    "value": 10.10
                },
                {
                    "key": "exponent",
                    "value": 1E2
                },
                {
                    "key": "negativeZero",
                    "value": -0
                },
                {
                    "key": "outsideDoubleRange",
                    "value": 1e400
                },
                {
                    "key": "long",
                    "value": 0.1234567890123456789
                }
            ],
            "whole": 10.0,
            "tenth": 1e1,
            "id": 12345678901234567890,
            "orders": [
                {
                    "id": 12345678901234567890
                },
                {
                    "id": 1
                }
            ]
        }
        """;

    private static readonly TimeSpan _generousBound = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("${{ data.a.b + 1 }}", "2")]
    [InlineData("${{ data.items.map(i => i.n * 10) }}", "[10,20]")]
    [InlineData("${{ ({x: 1, y: [true, null]}) }}", """{"x":1,"y":[true,null]}""")]
    [InlineData("${{ ({f: () => 1, u: undefined, k: 1}) }}", """{"k":1}""")]
    [InlineData("${{ var o = JSON.parse(data.s); o.v = 2; o }}", """{"v":2}""")]
    public void Evaluate_Expression_ReturnsJsonStringifyResult(string template, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(template, context: TestEvaluator.WithData(DataJson));

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    // The toJSON of the Proxy's only member revokes the Proxy after the serializer has started writing it.
    [Theory]
    [InlineData("var r = Proxy.revocable([{ toJSON() { r.revoke(); return 1; } }], {})", "[1]")]
    [InlineData("var r = Proxy.revocable({ a: { toJSON() { r.revoke(); return 1; } } }, {})", """{"a":1}""")]
    public void Evaluate_ProxyRevokedDuringConversion_MatchesJsonStringify(string setup, string expectedJson)
    {
        string? stringified = TestEvaluator.EvaluateString("${{ " + setup + "; JSON.stringify(r.proxy) }}")
            ?.GetValue<string>();

        JsonNode? result = TestEvaluator.EvaluateString("${{ " + setup + "; r.proxy }}");

        Assert.Equal(expectedJson, stringified);
        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Theory]
    [InlineData("${{ new Date(Date.UTC(2026,0,2)) }}", "2026-01-02T00:00:00.000Z")]
    [InlineData("${{ data.missing ?? 'none' }}", "none")]
    public void Evaluate_ExpressionGivingString_ReturnsText(string template, string expected)
    {
        JsonNode? result = TestEvaluator.EvaluateString(template, context: TestEvaluator.WithData(DataJson));

        Assert.Equal(expected, result?.GetValue<string>());
    }

    [Theory]
    [InlineData("${{ '\\ud800' }}")]
    [InlineData("x ${{ '\\ud800' }}")]
    [InlineData("${{ ['\\ud800'] }}")]
    [InlineData("${{ ({'\\ud800': 1}) }}")]
    [InlineData("${{ JSON.rawJSON('\"\\ud800\"') }}")]
    public void Evaluate_ResultWithUnpairedSurrogate_Throws(string template)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(template);

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_ResultWithSurrogatePair_Succeeds()
    {
        const string emoji = "\U0001F600";

        JsonNode? result = TestEvaluator.EvaluateString("${{ ({'\\ud83d\\ude00': '\\ud83d\\ude00'}) }}");

        KeyValuePair<string, JsonNode?> property = Assert.Single(result!.AsObject());
        Assert.Equal(emoji, property.Key);
        Assert.Equal(emoji, property.Value?.GetValue<string>());
    }

    [Fact]
    public void Evaluate_ContextValueNotWritableAsJson_ThrowsNamingTheEntry()
    {
        ExpressionContext context = new ExpressionContext()
            .WithData("order", JsonNode.Parse("{}"))
            .WithData("total", JsonValue.Create(double.NaN));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ 1 + 1 }}", context: context);

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Equal("The context value 'total' cannot be given to JavaScript.", bindingFailure.Message);
        Assert.IsType<ArgumentException>(bindingFailure.InnerException);
    }

    [Fact]
    public void Evaluate_ContextValueWithCycle_ThrowsNamingTheEntry()
    {
        List<object> cycle = [];
        cycle.Add(cycle);

        AssertCannotBind<JsonException>(JsonValue.Create(cycle));
    }

    [Fact]
    public void Evaluate_ContextValueOfUnsupportedType_ThrowsNamingTheEntry()
    {
        AssertCannotBind<NotSupportedException>(JsonValue.Create(new List<Type> { typeof(int) }));
    }

    [Theory]
    [InlineData("${{ undefined }}")]
    [InlineData("${{ NaN }}")]
    public void Evaluate_ValueWithoutJson_ReturnsNull(string template)
    {
        JsonNode? result = TestEvaluator.EvaluateString(template);

        Assert.Null(result);
    }

    [Theory]
    [InlineData("data.items.map")]
    [InlineData("data.constructor")]
    [InlineData("data.constructor ?? 'none'")]
    [InlineData("() => 1")]
    [InlineData("class Order {}; Order")]
    [InlineData("Promise.resolve(() => 1)")]
    public void Evaluate_ResultIsFunction_Throws(string expression)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            context: TestEvaluator.WithData(DataJson));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    // A declaration has no value of its own, so a script that ends in one does not give the function.
    [Theory]
    [InlineData("function f() {}", "null")]
    [InlineData("var f = () => 1", "null")]
    [InlineData("class A {}", "null")]
    [InlineData("1; function f() {}", "1")]
    [InlineData("data.missing ?? 'none'", "\"none\"")]
    [InlineData("Object.hasOwn(data, 'constructor') ? data.constructor : null", "null")]
    [InlineData("Object.assign(() => 1, { toJSON: () => 'text' })", "\"text\"")]
    [InlineData("({ a: () => 1, b: [() => 1] })", """{"b":[null]}""")]
    public void Evaluate_FunctionIsNotTheJsonResult_Succeeds(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            context: TestEvaluator.WithData(DataJson));

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    [Theory]
    [InlineData("data.values.decimal")]
    [InlineData("data.list.find(item => item.key === 'decimal').value")]
    [InlineData("data.list.filter(item => item.key === 'decimal')[0].value")]
    [InlineData("data.list.map(item => item.value)[0]")]
    [InlineData("data.list.reduce((found, item) => item.key === 'decimal' ? item.value : found, null)")]
    [InlineData("({ value: data.values.decimal }).value")]
    [InlineData("({ ...data.values }).decimal")]
    [InlineData("Object.assign({}, data.values).decimal")]
    [InlineData("(({ decimal: value }) => value)(data.values)")]
    [InlineData("[data.values.decimal].slice()[0]")]
    [InlineData("[data.values.decimal].sort()[0]")]
    [InlineData("[].concat(data.values.decimal)[0]")]
    [InlineData("Array.from([data.values.decimal])[0]")]
    [InlineData("data.missing ?? data.values.decimal")]
    [InlineData("null || data.values.decimal")]
    [InlineData("true ? data.values.decimal : 0")]
    [InlineData("Promise.resolve(data.values.decimal)")]
    [InlineData("Number(data.values.decimal)")]
    public void Evaluate_NumberReadUnchanged_KeepsSourceText(string expression)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", context: NumbersContext());

        Assert.Equal("10.10", result?.ToJsonString());
    }

    [Theory]
    [InlineData(
        "data.values",
        """{"decimal":10.10,"exponent":1E2,"negativeZero":-0,"outsideDoubleRange":1e400,"long":0.1234567890123456789}""")]
    [InlineData("data.list.map(item => item.value)", "[10.10,1E2,-0,1e400,0.1234567890123456789]")]
    public void Evaluate_NumbersReadUnchangedInsideResult_KeepSourceText(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", context: NumbersContext());

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Theory]
    [InlineData("data.values.decimal + 0", "10.1")]
    [InlineData("data.values.decimal * 1", "10.1")]
    [InlineData("Math.round(data.values.decimal)", "10")]
    [InlineData("'Price: ' + data.values.decimal", "\"Price: 10.1\"")]
    [InlineData("data.values.outsideDoubleRange * 1", "null")]
    [InlineData("Number(data.id)", "12345678901234567000")]
    public void Evaluate_ComputedNumber_HasJavaScriptText(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", context: NumbersContext());

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    [Fact]
    public void Evaluate_NumberReadUnchangedInInterpolation_KeepsSourceText()
    {
        JsonNode? result = TestEvaluator.EvaluateString("Price: ${{ data.values.decimal }}", context: NumbersContext());

        Assert.Equal("Price: 10.10", result?.GetValue<string>());
    }

    // 5 + 5 and the literal 10 are equal in value to the bound number, but are not the instance that was bound.
    [Theory]
    [InlineData("[5 + 5, data.whole, 10]", "[10,10.0,10]")]
    [InlineData("[5 + 5, data.tenth, 10]", "[10,1e1,10]")]
    public void Evaluate_EqualComputedNumber_DoesNotShareSourceText(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", context: NumbersContext());

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Theory]
    [InlineData("data.id", "12345678901234567890")]
    [InlineData("({ order: { id: data.id } })", """{"order":{"id":12345678901234567890}}""")]
    [InlineData("data.orders.filter(order => order.id === 12345678901234567890n)", """[{"id":12345678901234567890}]""")]
    [InlineData("'orders/' + data.id", "\"orders/12345678901234567890\"")]
    [InlineData("`orders/${data.id}`", "\"orders/12345678901234567890\"")]
    public void Evaluate_IntegerOutsideSafeRange_IsExactBigInt(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", context: NumbersContext());

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_BigIntPlusNumber_ThrowsTypeError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ data.id + 1 }}",
            context: NumbersContext());

        Assert.Equal("TypeError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Theory]
    [InlineData("9007199254740991", "number")]
    [InlineData("-9007199254740991", "number")]
    [InlineData("9007199254740992", "bigint")]
    [InlineData("-9007199254740992", "bigint")]
    public void Evaluate_IntegerAtSafeRangeBoundary_HasExpectedTypeAndExactText(string text, string expectedType)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [typeof data, data] }}",
            context: new ExpressionContext().WithData("data", JsonNode.Parse(text)));

        Assert.Equal($"[\"{expectedType}\",{text}]", result?.ToJsonString());
    }

    // Converting a BigInt to text takes time that grows with the square of its digits, so a longer integer from
    // the context is a number instead. It still keeps its source text when it is read unchanged.
    [Theory]
    [InlineData("1", 1_000, "bigint")]
    [InlineData("-1", 1_000, "bigint")]
    [InlineData("1", 1_001, "number")]
    public void Evaluate_IntegerOfManyDigits_IsBigIntUpToOneThousandDigits(
        string firstDigit,
        int digits,
        string expectedType)
    {
        string text = firstDigit + new string('0', digits - 1);

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [typeof data, data] }}",
            context: new ExpressionContext().WithData("data", JsonNode.Parse(text)));

        Assert.Equal($"[\"{expectedType}\",{text}]", result?.ToJsonString());
    }

    [Theory]
    [InlineData("-(2n ** 64n)", "-18446744073709551616")]
    [InlineData("[1n, -1n, 0n]", "[1,-1,0]")]
    [InlineData("Object(10n)", "10")]
    public void Evaluate_ScriptBigInt_IsWrittenAsExactInteger(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}");

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_ScriptBigIntAtConfiguredLength_Succeeds()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxResultLength = 31,
        };

        JsonNode? result = TestEvaluator.EvaluateString("${{ 10n ** 30n }}", options);

        Assert.Equal("1" + new string('0', 30), result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_ScriptBigIntOverConfiguredLength_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxResultLength = 31,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ -(10n ** 30n) }}", options);

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    // The length is checked before the integer is written as text.
    [Fact]
    public void Evaluate_HugeScriptBigIntUnderDefaultOptions_FailsBeforeWritingIt()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ 10n ** 20000n }}");

        InvalidOperationException failure = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains("BigInt", failure.Message, StringComparison.Ordinal);
        Assert.True(stopwatch.Elapsed < _generousBound, $"Took {stopwatch.Elapsed}.");
    }

    // JavaScript's own rule. Writing the integer here would let JSON.parse round it.
    [Fact]
    public void Evaluate_JsonStringifyOfLargeInteger_ThrowsTypeError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ JSON.stringify(data) }}",
            context: NumbersContext());

        Assert.Equal("TypeError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Fact]
    public void Evaluate_ProtoKeyInContext_IsOwnPropertyAndPrototypeIsUnchanged()
    {
        string json =
            """
            {
                "__proto__": {
                    "polluted": true
                }
            }
            """;

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [Object.getPrototypeOf(data) === Object.prototype, Object.keys(data), data.__proto__.polluted] }}",
            context: TestEvaluator.WithData(json));

        Assert.Equal("""[true,["__proto__"],true]""", result?.ToJsonString());
    }

    // JavaScript lists integer-like keys first, in number order. A key that Object.prototype also has reads the data.
    [Fact]
    public void Evaluate_ContextObjectOfEveryKindOfKeyAndValue_IsReadBack()
    {
        string json =
            """
            {
                "b": true,
                "10": false,
                "9": null,
                "01": [],
                "": {},
                "é": "e acute",
                "length": 7,
                "constructor": "own"
            }
            """;

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [data, data.constructor, data.length, data['']] }}",
            context: TestEvaluator.WithData(json));

        JsonNode? expected = JsonNode.Parse(
            """
            [
                {
                    "9": null,
                    "10": false,
                    "b": true,
                    "01": [],
                    "": {},
                    "é": "e acute",
                    "length": 7,
                    "constructor": "own"
                },
                "own",
                7,
                {}
            ]
            """);
        Assert.Equal(expected?.ToJsonString(), result?.ToJsonString());
    }

    [Theory]
    [InlineData("this")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("undefined")]
    [InlineData("NaN")]
    [InlineData("__proto__")]
    [InlineData("class")]
    [InlineData("delete")]
    public void Evaluate_ContextNameReservedInJavaScript_ThrowsNamingTheEntry(string name)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ 1 }}",
            context: new ExpressionContext().WithData(name, 1));

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Contains($"'{name}'", bindingFailure.Message, StringComparison.Ordinal);
    }

    // The words are reserved only in strict mode, in modules or in async and generator functions. JSON replaces the
    // global that the result conversion uses.
    [Theory]
    [InlineData("await")]
    [InlineData("yield")]
    [InlineData("implements")]
    [InlineData("interface")]
    [InlineData("let")]
    [InlineData("package")]
    [InlineData("private")]
    [InlineData("protected")]
    [InlineData("public")]
    [InlineData("static")]
    [InlineData("JSON")]
    public void Evaluate_ContextNameUsableInJavaScript_ReadsTheData(string name)
    {
        JsonNode? data = JsonNode.Parse(
            """
            {
                "x": [
                    1
                ]
            }
            """);

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + name + ".x }}",
            context: new ExpressionContext().WithData(name, data));

        Assert.Equal("[1]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_DuplicateKeysInContext_LastValueWins()
    {
        string json =
            """
            {
                "amount": 1,
                "amount": 2.50
            }
            """;

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [data.amount, Object.keys(data)] }}",
            context: TestEvaluator.WithData(json));

        Assert.Equal("""[2.50,["amount"]]""", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_ContextValueWrappingDotNetDecimal_KeepsItsText()
    {
        ExpressionContext context = new ExpressionContext().WithData("amount", JsonValue.Create(10.10m));

        JsonNode? result = TestEvaluator.EvaluateString("${{ [amount] }}", context: context);

        Assert.Equal("[10.10]", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_ContextLargerThanMemoryLimit_Succeeds()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MemoryLimitBytes = 1024 * 1024,
        };
        ExpressionContext context = new ExpressionContext().WithData("order", LargeOrder());

        JsonNode? result = TestEvaluator.EvaluateString("${{ order.length }}", options, context);

        Assert.Equal("100000", result?.ToJsonString());
    }

    // Binding and the script each take 300 ms, less than the limit.
    [Fact]
    public void Evaluate_BindingAndScriptTogetherOverExpressionTimeout_ThrowsTimeout()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
            MaxStatements = TestEvaluator.ManyStatements,
            MemoryLimitBytes = TestEvaluator.MuchMemory,
        };
        WriteHook slowWrite = new(() => Thread.Sleep(300));
        ExpressionContext context = new ExpressionContext().WithData("order", JsonValue.Create(slowWrite));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            TestEvaluator.BusyLoopFor300Milliseconds,
            options,
            context);

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    // Whichever entry is bound first passes the limit, so the other must not be reached.
    [Fact]
    public void Evaluate_ExpressionTimeoutDuringBinding_StopsBinding()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(100),
        };
        int writtenEntries = 0;
        WriteHook slowWrite = new(() =>
        {
            writtenEntries++;
            Thread.Sleep(300);
        });
        ExpressionContext context = new ExpressionContext()
            .WithData("order", JsonValue.Create(slowWrite))
            .WithData("customer", JsonValue.Create(slowWrite));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ 1 }}", options, context);

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal(1, writtenEntries);
    }

    // Whichever entry is bound first cancels, so the other must not be reached.
    [Fact]
    public void Evaluate_CancelledDuringBinding_StopsBinding()
    {
        using CancellationTokenSource caller = new();
        int writtenEntries = 0;
        WriteHook cancelOnWrite = new(() =>
        {
            writtenEntries++;
            caller.Cancel();
        });
        ExpressionContext context = new ExpressionContext()
            .WithData("order", JsonValue.Create(cancelOnWrite))
            .WithData("customer", JsonValue.Create(cancelOnWrite));
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString("${{ 1 }}", context, caller.Token));

        Assert.Equal(1, writtenEntries);
    }

    [Fact]
    public void Evaluate_OutOfMemoryWhileCancelled_IsNotReportedAsCancellation()
    {
        using CancellationTokenSource caller = new();
        WriteHook cancelAndRunOut = new(() =>
        {
            caller.Cancel();
            throw new InsufficientMemoryException();
        });
        ExpressionContext context = new ExpressionContext().WithData("order", JsonValue.Create(cancelAndRunOut));
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

        Assert.Throws<InsufficientMemoryException>(
            () => evaluator.EvaluateString("${{ 1 }}", context, caller.Token));
    }

    [Fact]
    public void Evaluate_UnknownName_ThrowsReferenceError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ nope }}",
            context: TestEvaluator.WithData(DataJson));

        Assert.Equal("JavaScript", exception.Language);
        Assert.Equal("ReferenceError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Fact]
    public void Evaluate_PropertyOfMissingValue_ThrowsTypeError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ data.missing.x }}",
            context: TestEvaluator.WithData(DataJson));

        Assert.Equal("TypeError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Fact]
    public void Evaluate_InvalidJavaScript_ThrowsSyntaxError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ 1 + }}");

        Assert.Equal("JavaScript", exception.Language);
        Assert.Equal("SyntaxError", TestEvaluator.JavaScriptErrorName(exception));
    }

    private static ExpressionContext NumbersContext()
    {
        return TestEvaluator.WithData(NumbersJson);
    }

    private static JsonNode? LargeOrder()
    {
        IEnumerable<string> items = Enumerable.Repeat("""{"sku":"PEN-01","price":10.10,"quantity":2}""", 100_000);

        return JsonNode.Parse("[" + string.Join(',', items) + "]");
    }

    // Runs an action when the context value is written out for binding.
    private sealed class WriteHook(Action onWrite)
    {
        public int Value
        {
            get
            {
                onWrite();

                return 1;
            }
        }
    }

    private static void AssertCannotBind<TInnerException>(JsonNode? value)
        where TInnerException : Exception
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ 1 }}",
            context: new ExpressionContext().WithData("order", value));

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Equal("The context value 'order' cannot be given to JavaScript.", bindingFailure.Message);
        Assert.IsType<TInnerException>(bindingFailure.InnerException);
    }
}
