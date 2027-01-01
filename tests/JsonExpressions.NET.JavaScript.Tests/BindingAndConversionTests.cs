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
            "whole": 10.0
        }
        """;

    [Theory]
    [InlineData("new Date(order.placedAt)", "\"2026-12-22T09:30:00.000Z\"")]
    [InlineData("({ f: () => 1, u: undefined, k: 1 })", """{"k":1}""")]
    [InlineData("({ total: new Map([['pen', 2]]) })", """{"total":{}}""")]
    [InlineData("undefined", "null")]
    public void Evaluate_Expression_GivesWhatJsonStringifyGives(string expression, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ " + expression + " }}",
            expressionContext: TestShop.CreateContext());

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    [Theory]
    [InlineData("${{ '\\ud800' }}")]
    [InlineData("${{ ['\\ud800'] }}")]
    public void Evaluate_ResultWithUnpairedSurrogate_Throws(string value)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(value);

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

        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
            "${{ total }}",
            expressionContext: expressionContext);

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Equal("JavaScript cannot use the variable 'total'.", bindingFailure.Message);
        Assert.IsType<ArgumentException>(bindingFailure.InnerException);
    }

    [Theory]
    [InlineData("() => 1")]
    [InlineData("Promise.resolve(() => 1)")]
    public void Evaluate_ResultIsFunction_Throws(string expression)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure("${{ " + expression + " }}");

        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal(
            "The result is a function, which cannot be written as JSON. Add () to call it.",
            exception.InnerException.Message);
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

    // 5 + 5 and the literal 10 are equal in value to the bound number, but are not the instance that was bound.
    [Fact]
    public void Evaluate_EqualComputedNumber_DoesNotShareSourceText()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [5 + 5, data.whole, 10] }}",
            expressionContext: NumbersContext());

        Assert.Equal("[10,10.0,10]", result?.ToJsonString());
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

    [Fact]
    public void Evaluate_BigInt_IsWrittenAsExactInteger()
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ -(2n ** 64n) }}");

        Assert.Equal("-18446744073709551616", result?.ToJsonString());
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

        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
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
    [InlineData("with")]
    public void Evaluate_VariableNameReservedInJavaScript_ThrowsNamingTheVariable(string name)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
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

        TestEvaluator.EvaluateStringExpectingFailure(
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

        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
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

        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
            TestEvaluator.BusyLoopFor300Milliseconds.Replace("${{", "${{ order;", StringComparison.Ordinal),
            options,
            expressionContext);

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    [Theory]
    [InlineData("1", 0)]
    [InlineData("[order, order]", 1)]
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

        JsonExpressionException exception = TestEvaluator.EvaluateStringExpectingFailure(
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
