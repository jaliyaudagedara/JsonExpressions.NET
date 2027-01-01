using System.Diagnostics;
using System.Text.Json.Nodes;
using Jint.Runtime;
using JsonExpressions.NET.Tests;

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

    [Theory]
    [InlineData("var gift = JSON.parse(order.giftOptions); gift.fee = 2.5; gift", """{"wrap":"paper","fee":2.5}""")]
    [InlineData("parseFloat(customer.storeCredit) + 50", "92.5")]
    [InlineData("order.items.map(item => item.quantity * 10)", "[20,10]")]
    [InlineData("order.items[2]", "null")]
    [InlineData("order.items['0']", """{"sku":"PEN-01","name":"pen","price":10.10,"quantity":2}""")]
    [InlineData("order.missing ?? 'none'", "\"none\"")]
    [InlineData("new Date(order.placedAt)", "\"2026-12-22T09:30:00.000Z\"")]
    [InlineData("({ x: 1, y: [true, null] })", """{"x":1,"y":[true,null]}""")]
    [InlineData("({ f: () => 1, u: undefined, k: 1 })", """{"k":1}""")]
    [InlineData("undefined", "null")]
    [InlineData("NaN", "null")]
    public void Evaluate_Expression_GivesWhatJsonStringifyGives(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: TestShop.CreateContext());

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    [Fact]
    public void EvaluateJson_OrderConfirmation_GivesItsJson()
    {
        JsonNode? order = JsonNode.Parse(
            """
            {
                "items": [
                    {
                        "price": 10.10,
                        "quantity": 2
                    },
                    {
                        "price": 4.50,
                        "quantity": 1
                    }
                ]
            }
            """);
        JsonNode? customer = JsonNode.Parse(
            """
            {
                "name": "John Doe"
            }
            """);
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", order)
            .WithNode("customer", customer);
        string json =
            """
            {
                "greeting": "Hi ${{ customer.name }}",
                "firstPrice": "${{ order.items[0].price }}",
                "itemCount": "${{ order.items.length }}",
                "subtotal": "${{ order.items.reduce((sum, item) => sum + item.price * item.quantity, 0) }}",
                "replyTo": "support@example.com"
            }
            """;
        string expectedJson =
            """
            {
                "greeting": "Hi John Doe",
                "firstPrice": 10.10,
                "itemCount": 2,
                "subtotal": 24.7,
                "replyTo": "support@example.com"
            }
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(json, expressionContext);

        Assert.Equal(JsonNode.Parse(expectedJson)!.ToJsonString(), result?.ToJsonString());
    }

    [Theory]
    [InlineData("${{ '\\ud800' }}")]
    [InlineData("${{ ['\\ud800'] }}")]
    public void Evaluate_ResultWithUnpairedSurrogate_Throws(string value)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(value);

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
    public void Evaluate_VariableNotWritableAsJson_ThrowsNamingTheVariable()
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithJson("order", "{}")
            .WithNode("total", new JsonArray(double.NaN));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ total }}",
            expressionContext: expressionContext);

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Equal("JavaScript cannot use the variable 'total'.", bindingFailure.Message);
        Assert.IsType<ArgumentException>(bindingFailure.InnerException);
    }

    [Theory]
    [InlineData("data.items.map")]
    [InlineData("data.constructor")]
    [InlineData("() => 1")]
    [InlineData("Promise.resolve(() => 1)")]
    public void Evaluate_ResultIsFunction_Throws(string expression)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            expressionContext: TestEvaluator.WithJson("data", DataJson));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    // A declaration has no value of its own, so a script that ends in one does not give the function.
    [Theory]
    [InlineData("function f() {}", "null")]
    [InlineData("var f = () => 1", "null")]
    [InlineData("1; function f() {}", "1")]
    [InlineData("data.missing ?? 'none'", "\"none\"")]
    [InlineData("Object.hasOwn(data, 'constructor') ? data.constructor : null", "null")]
    [InlineData("({ a: () => 1, b: [() => 1] })", """{"b":[null]}""")]
    public void Evaluate_FunctionIsNotTheJsonResult_Succeeds(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: TestEvaluator.WithJson("data", DataJson));

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    [Theory]
    [InlineData("data.values.decimal")]
    [InlineData("data.list.find(item => item.key === 'decimal').value")]
    [InlineData("data.list.map(item => item.value)[0]")]
    [InlineData("({ ...data.values }).decimal")]
    [InlineData("data.missing ?? data.values.decimal")]
    [InlineData("true ? data.values.decimal : 0")]
    [InlineData("Promise.resolve(data.values.decimal)")]
    public void Evaluate_NumberReadUnchanged_KeepsSourceText(string expression)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: NumbersContext());

        Assert.Equal("10.10", result?.ToJsonString());
    }

    [Theory]
    [InlineData(
        "data.values",
        """{"decimal":10.10,"exponent":1E2,"negativeZero":-0,"outsideDoubleRange":1e400,"long":0.1234567890123456789}""")]
    [InlineData("data.list.map(item => item.value)", "[10.10,1E2,-0,1e400,0.1234567890123456789]")]
    public void Evaluate_NumbersReadUnchangedInsideResult_KeepSourceText(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: NumbersContext());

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
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: NumbersContext());

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    // 5 + 5 and the literal 10 are equal in value to the bound number, but are not the instance that was bound.
    [Theory]
    [InlineData("[5 + 5, data.whole, 10]", "[10,10.0,10]")]
    [InlineData("[5 + 5, data.tenth, 10]", "[10,1e1,10]")]
    public void Evaluate_EqualComputedNumber_DoesNotShareSourceText(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: NumbersContext());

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
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: NumbersContext());

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    // JavaScript's own rules. Writing the integer in JSON.stringify would let JSON.parse round it.
    [Theory]
    [InlineData("data.id + 1")]
    [InlineData("JSON.stringify(data)")]
    public void Evaluate_LargeIntegerPlusNumberOrInJsonStringify_Throws(string expression)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            expressionContext: NumbersContext());

        Assert.IsType<JavaScriptException>(exception.InnerException);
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
            expressionContext: new ExpressionContext()
                .WithJson("data", text));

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
            expressionContext: new ExpressionContext()
                .WithJson("data", text));

        Assert.Equal($"[\"{expectedType}\",{text}]", result?.ToJsonString());
    }

    [Theory]
    [InlineData("-(2n ** 64n)", "-18446744073709551616")]
    [InlineData("[1n, -1n, 0n]", "[1,-1,0]")]
    public void Evaluate_BigInt_IsWrittenAsExactInteger(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}");

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_BigIntAtConfiguredLength_Succeeds()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxResultLength = 31,
        };

        JsonNode? result = TestEvaluator.EvaluateString("${{ 10n ** 30n }}", options);

        Assert.Equal("1" + new string('0', 30), result?.ToJsonString());
    }

    // The length is checked before the integer is written as text.
    [Fact]
    public void Evaluate_HugeBigIntUnderDefaultOptions_FailsBeforeWritingIt()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ 10n ** 20000n }}");

        InvalidOperationException failure = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains("BigInt", failure.Message, StringComparison.Ordinal);
        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void Evaluate_ProtoKeyInVariable_IsOwnPropertyAndPrototypeIsUnchanged()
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
            expressionContext: TestEvaluator.WithJson("data", json));

        Assert.Equal("""[true,["__proto__"],true]""", result?.ToJsonString());
    }

    // JavaScript lists integer-like keys first, in number order. A key that Object.prototype also has reads the data.
    [Fact]
    public void Evaluate_VariableObjectOfEveryKindOfKeyAndValue_IsReadBack()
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
            expressionContext: TestEvaluator.WithJson("data", json));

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
    [InlineData("undefined")]
    [InlineData("__proto__")]
    [InlineData("class")]
    public void Evaluate_VariableNameReservedInJavaScript_ThrowsNamingTheVariable(string name)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ 1 }}",
            expressionContext: new ExpressionContext()
                .WithNode(name, 1));

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Equal(
            $"The name '{name}' is reserved in JavaScript. Give the variable another name.",
            bindingFailure.Message);
    }

    [Fact]
    public void Evaluate_VariableNameReservedInJavaScript_IsFoundBeforeAnEngineIsConfigured()
    {
        int calls = 0;
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = _ => Interlocked.Increment(ref calls),
        };

        TestEvaluator.EvaluateExpectingFailure(
            "${{ 1 }}",
            options,
            new ExpressionContext()
                .WithNode("class", 1));

        Assert.Equal(0, calls);
    }

    // The words are reserved only in strict mode, in modules or in async functions. JSON replaces the global that the
    // result conversion uses.
    [Theory]
    [InlineData("await")]
    [InlineData("let")]
    [InlineData("public")]
    [InlineData("JSON")]
    public void Evaluate_VariableNameUsableInJavaScript_ReadsTheVariable(string name)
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
            expressionContext: new ExpressionContext()
                .WithNode(name, data));

        Assert.Equal("[1]", result?.ToJsonString());
    }

    // The limit is checked before each statement, so after the variable is read.
    [Fact]
    public void Evaluate_VariableLargerThanMemoryLimit_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxMemoryBytes = 1024 * 1024,
        };
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", LargeOrder());

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ const items = order; items.length }}",
            options,
            expressionContext);

        Assert.IsType<MemoryLimitExceededException>(exception.InnerException);
    }

    // Binding and the script each take 300 ms, less than the limit.
    [Fact]
    public void Evaluate_BindingAndExpressionTogetherOverExpressionTimeout_ThrowsTimeout()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
            MaxStatements = TestEvaluator.ManyStatements,
            MaxMemoryBytes = TestEvaluator.MuchMemory,
        };
        WriteHook slowWrite = new(() => Thread.Sleep(300));
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", JsonValue.Create(slowWrite));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            TestEvaluator.BusyLoopFor300Milliseconds.Replace("${{", "${{ order;", StringComparison.Ordinal),
            options,
            expressionContext);

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    [Theory]
    [InlineData("1", 0)]
    [InlineData("'order' in globalThis", 0)]
    [InlineData("order", 1)]
    [InlineData("[order, order]", 1)]
    [InlineData("globalThis['order']", 1)]
    [InlineData("(() => { order.Value = 2; return order.Value; })()", 1)]
    public void Evaluate_Variable_IsConvertedOnceAndOnlyWhenItIsRead(string expression, int expected)
    {
        int written = 0;
        WriteHook hook = new(() => written++);
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", JsonValue.Create(hook));

        TestEvaluator.EvaluateString($"${{{{ {expression} }}}}", expressionContext: expressionContext);

        Assert.Equal(expected, written);
    }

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
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", JsonValue.Create(slowWrite))
            .WithNode("customer", JsonValue.Create(slowWrite));

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ [order, customer] }}",
            options,
            expressionContext);

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal(1, writtenEntries);
    }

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
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", JsonValue.Create(cancelOnWrite))
            .WithNode("customer", JsonValue.Create(cancelOnWrite));
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString("${{ [order, customer] }}", expressionContext, caller.Token));

        Assert.Equal(1, writtenEntries);
    }

    private static ExpressionContext NumbersContext()
    {
        return TestEvaluator.WithJson("data", NumbersJson);
    }

    private static JsonNode? LargeOrder()
    {
        IEnumerable<string> items = Enumerable.Repeat("""{"sku":"PEN-01","price":10.10,"quantity":2}""", 100_000);

        return JsonNode.Parse("[" + string.Join(',', items) + "]");
    }

    // Runs an action when the variable is written out for binding.
    private sealed class WriteHook
    {
        private readonly Action _onWrite;

        public WriteHook(Action onWrite)
        {
            _onWrite = onWrite;
        }

        public int Value
        {
            get
            {
                _onWrite();

                return 1;
            }
        }
    }
}
