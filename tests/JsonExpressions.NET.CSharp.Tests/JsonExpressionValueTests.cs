using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using JsonExpressions.NET.CSharp.Values;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class JsonExpressionValueTests
{
    private const string LongInteger = "123456789012345678901234567890123456789";

    private const string NullError = "The value is null or missing. Use '??' to give a default.";

    private const string TooLongError =
        "The number is too large for decimal, which C# expressions calculate with. Use To<BigInteger>() or "
        + "To<double>().";

    private const string OrderJson =
        """
        {
            "status": "paid",
            "total": 24.70,
            "vip": true,
            "note": null,
            "currency": "NZD",
            "position": 1,
            "rates": {
                "NZD": 1,
                "USD": 0.6
            },
            "items": [
                {
                    "sku": "PEN-01"
                },
                {
                    "sku": "NB-02"
                }
            ]
        }
        """;

    private static readonly DateTime _placedAt = new(2026, 12, 22, 9, 30, 0, DateTimeKind.Utc);

    private static readonly Guid _guid = new("0f8fad5b-d9cb-469f-a165-70867728950e");

    private static readonly JsonExpressionValue _order = Parse(OrderJson);

    public static TheoryData<JsonNode, string, string> NodesMadeInCode => new()
    {
        { JsonValue.Create(10.5), "10.5", "10.50" },
        { JsonValue.Create(1e300), "1E+300", "1e300" },
        { JsonValue.Create(10.10m), "10.10", "10.1" },
        { JsonValue.Create(long.MinValue), "-9223372036854775808", "-9223372036854775808.0" },
        { JsonValue.Create(ulong.MaxValue), "18446744073709551615", "18446744073709551615.0" },
        { JsonValue.Create(_placedAt), "\"2026-12-22T09:30:00Z\"", "\"2026-12-22T09:30:00Z\"" },
        { JsonValue.Create(_guid), $"\"{_guid}\"", $"\"{_guid}\"" },
        { JsonValue.Create('x'), "\"x\"", "\"x\"" },
        {
            JsonValue.Create(new OrderLine("PEN-01", 2))!,
            "{\"Sku\":\"PEN-01\",\"Quantity\":2}",
            "{\"Quantity\":2.0,\"Sku\":\"PEN-01\"}"
        },
        { JsonValue.Create(new[] { 1, 2 })!, "[1,2]", "[1.0,2]" },
    };

    [Theory]
    [InlineData("10.10")]
    [InlineData("1.50E2")]
    [InlineData("-0.0")]
    [InlineData("1e300")]
    [InlineData(LongInteger)]
    public void FromNode_Number_IsSerializedUnchanged(string number)
    {
        Assert.Equal(number, Serialize(Parse(number)));
    }

    // A stack overflow would end the process.
    [Theory]
    [InlineData("a == b")]
    [InlineData("new[] { a, b }.Distinct().Count()")]
    public void Evaluate_ComparisonOfVeryDeepVariables_Throws(string expression)
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("a", CreateNestedArray(100_000))
            .WithNode("b", CreateNestedArray(100_000));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.Evaluate(expression, expressionContext));

        Assert.IsType<InsufficientExecutionStackException>(exception.InnerException);
    }

    [Fact]
    public void FromNode_Null_GivesNull()
    {
        Assert.Null(JsonExpressionValue.FromNode(null));
        Assert.Null(JsonExpressionValue.FromNode(JsonValue.Create(JsonDocument.Parse("null").RootElement)));
        Assert.Null(_order["note"]);
    }

    [Theory]
    [MemberData(nameof(NodesMadeInCode))]
    public void FromNode_NodeMadeInCode_IsReturnedAndComparedByValue(JsonNode node, string expected, string equalJson)
    {
        JsonExpressionValue value = JsonExpressionValue.FromNode(node)!;
        JsonExpressionValue equal = Parse(equalJson);

        Assert.Equal(expected, Serialize(value));
        Assert.True(value == equal);
        Assert.True(equal == value);
        Assert.Equal(equal.GetHashCode(), value.GetHashCode());
    }

    [Fact]
    public void FromNode_NodeMadeInCode_IsRead()
    {
        Assert.Equal(10.5m, (decimal)JsonExpressionValue.FromNode(JsonValue.Create(10.5)));
        Assert.Equal(1e300, (double)JsonExpressionValue.FromNode(JsonValue.Create(1e300)));
        Assert.Equal(1e30f, (float)JsonExpressionValue.FromNode(JsonValue.Create(1e30)));
        Assert.Equal(10.10m, (decimal)JsonExpressionValue.FromNode(JsonValue.Create(10.10m)));
        Assert.Equal(long.MinValue, (long)JsonExpressionValue.FromNode(JsonValue.Create(long.MinValue)));
        Assert.Equal(ulong.MaxValue, (decimal)JsonExpressionValue.FromNode(JsonValue.Create(ulong.MaxValue)));
        Assert.Equal("2026-12-22T09:30:00Z", (string?)JsonExpressionValue.FromNode(JsonValue.Create(_placedAt)));
        Assert.Equal(_placedAt, JsonExpressionValue.FromNode(JsonValue.Create(_placedAt)).To<DateTime>());
        Assert.Equal(_guid.ToString(), JsonExpressionValue.FromNode(JsonValue.Create(_guid))!.ToString());
        Assert.Equal("x!", (string?)(JsonExpressionValue.FromNode(JsonValue.Create('x')) + "!"));
        Assert.Equal(
            "PEN-01",
            (string?)JsonExpressionValue.FromNode(JsonValue.Create(new OrderLine("PEN-01", 2)))!["Sku"]);
        Assert.Equal(2, (int)JsonExpressionValue.FromNode(JsonValue.Create(new[] { 1, 2 }))![1]);
    }

    [Fact]
    public void Arithmetic_NumberTooLargeForDecimal_ThrowsOverflowException()
    {
        Assert.Equal(TooLongError, Assert.Throws<OverflowException>(() => Parse(LongInteger) + 1).Message);
        Assert.Equal(TooLongError, Assert.Throws<OverflowException>(() => Parse("1e300") * 2).Message);
        Assert.Equal(TooLongError, Assert.Throws<OverflowException>(() => (int)Parse(LongInteger)).Message);
        Assert.Equal(TooLongError, Assert.Throws<OverflowException>(() => Parse(LongInteger) > 1).Message);
    }

    [Theory]
    [InlineData("1e-30")]
    [InlineData("-1e-30")]
    [InlineData("0.00000000000000000000000000001")]
    [InlineData("1e-99999999999")]
    public void Arithmetic_NumberTooSmallForDecimal_ThrowsOverflowException(string number)
    {
        const string expected =
            "The number is too small for decimal, which C# expressions calculate with. Use To<double>().";
        JsonExpressionValue tiny = Parse(number);

        Assert.Equal(expected, Assert.Throws<OverflowException>(() => tiny * 1).Message);
        Assert.Equal(expected, Assert.Throws<OverflowException>(() => tiny > 0).Message);
        Assert.Equal(expected, Assert.Throws<OverflowException>(() => (decimal)tiny).Message);
    }

    [Fact]
    public void Arithmetic_ZeroOrNumberThatDecimalRounds_Works()
    {
        Assert.Equal(0m, (decimal)Parse("0e-99"));
        Assert.Equal(0m, (decimal)Parse("-0.0"));
        Assert.Equal(0.0000000000000000000000000001m, (decimal)Parse("1e-28"));
        Assert.Equal(0.3333333333333333333333333333m, (decimal)Parse("0.33333333333333333333333333333333"));
        Assert.Equal(1e-30, (double)Parse("1e-30"));
    }

    [Fact]
    public void To_NumberTooLargeForDecimal_GivesBigIntegerOrDouble()
    {
        BigInteger longInteger = BigInteger.Parse(LongInteger, CultureInfo.InvariantCulture);

        Assert.Equal(longInteger, Parse(LongInteger).To<BigInteger>());
        Assert.Equal(1.2345678901234568E+38, Parse(LongInteger).To<double>());
        Assert.Equal(BigInteger.Pow(10, 300), Parse("1e300").To<BigInteger>());
        Assert.Equal(1e300, Parse("1e300").To<double>());
        Assert.Equal([150, longInteger], Parse($"[1.50E2, {LongInteger}]").To<List<BigInteger>>());
    }

    // To is a method, not a property that is read.
    [Fact]
    public void To_NullOrMissingValue_SaysThatItCannotBeCalled()
    {
        JsonExpressionValue? missing = Parse("{}")["total"];

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => missing.To<int>());

        Assert.Equal(
            "Cannot call 'To': the value before it is null or missing. Use '?.' to get null instead.",
            exception.Message);
    }

    [Theory]
    [InlineData("2.5")]
    [InlineData("\"2\"")]
    [InlineData("1e10000")]
    [InlineData("1e999999999")]
    [InlineData("1e-999999999")]
    [InlineData("1e99999999999")]
    public void To_NotAnIntegerOrTooLong_ThrowsJsonException(string json)
    {
        Assert.Throws<JsonException>(() => Parse(json).To<BigInteger>());
    }

    [Fact]
    public void To_IntegerWithTheMostDigitsAllowed_IsExact()
    {
        Assert.Equal(BigInteger.Pow(10, 9_999), Parse("1e9999").To<BigInteger>());
    }

    [Fact]
    public void To_CamelCaseJson_FillsPascalCaseProperties()
    {
        JsonExpressionValue value = Parse(
            """
            [
                {
                    "sku": "PEN-01",
                    "quantity": 2
                }
            ]
            """);

        Assert.Equal([new OrderLine("PEN-01", 2)], value.To<List<OrderLine>>());
    }

    [Fact]
    public void To_ClassWithJsonExpressionValueProperty_KeepsItsValue()
    {
        JsonExpressionValue value = Parse(
            """
            {
                "tag": 10.10
            }
            """);

        Tagged tagged = value.To<Tagged>();

        Assert.Equal("10.10", tagged.Tag?.ToString());
    }

    // A cast to int? gives null for it.
    [Fact]
    public void To_MissingValueAsNullableType_Throws()
    {
        JsonExpressionValue? missing = Parse("{}")["total"];

        Assert.Throws<InvalidOperationException>(() => missing.To<int?>());
        Assert.Null(missing?.To<int>());
    }

    [Fact]
    public void To_ConverterThatGivesNullForAValue_ThrowsNamingTheType()
    {
        JsonException exception = Assert.Throws<JsonException>(() => Parse("\"\"").To<Coupon>());

        Assert.Equal(
            $"The converter of '{typeof(Coupon)}' gave null.",
            exception.Message);
    }

    [Fact]
    public void GetProperty_NullValue_ThrowsClearError()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => JsonExpressionValue.GetProperty(null, "x"));

        Assert.Equal(
            "Cannot read 'x': the value before it is null or missing. Use '?.' to get null instead.",
            exception.Message);
    }

    [Fact]
    public void GetProperty_MissingProperty_GivesNull()
    {
        Assert.Null(JsonExpressionValue.GetProperty(_order, "totl"));
    }

    [Theory]
    [InlineData("5", "price", "Cannot read 'price': the value before it is a number, not an object.")]
    [InlineData("[]", "price", "Cannot read 'price': the value before it is an array, not an object.")]
    [InlineData("\"a\"", "Count", "Cannot read 'Count': the value before it is a string, not an object.")]
    [InlineData("true", "Length", "Cannot read 'Length': the value before it is a boolean, not an object.")]
    public void GetProperty_NotAnObject_Throws(string json, string name, string expected)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => JsonExpressionValue.GetProperty(Parse(json), name));

        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public void Indexer_NamePositionAndJsonExpressionValue_ReadTheValue()
    {
        Assert.Equal("paid", (string?)_order["status"]);
        Assert.Equal("PEN-01", (string?)_order["items"]![0]!["sku"]);
        Assert.Equal("NB-02", (string?)_order["items"]![^1]!["sku"]);
        Assert.Equal(1, (int)_order["rates"]![_order["currency"]!]);
        Assert.Equal("NB-02", (string?)_order["items"]![_order["position"]!]!["sku"]);
    }

    [Fact]
    public void Indexer_WrongKind_Throws()
    {
        Assert.Equal(
            "The value is an object, not an array.",
            Assert.Throws<InvalidOperationException>(() => _order[0]).Message);
        Assert.Equal(
            "The value is an object, not an array.",
            Assert.Throws<InvalidOperationException>(() => _order[-1]).Message);
        Assert.Equal(
            "The value is a string, not an array.",
            Assert.Throws<InvalidOperationException>(() => _order["status"]![^1]).Message);
        Assert.Equal(
            "The value is an array, not an object.",
            Assert.Throws<InvalidOperationException>(() => _order["items"]!["sku"]).Message);
        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => _order[_order["note"]!]).Message);
    }

    [Fact]
    public void Indexer_PositionOutsideArray_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _order["items"]![2]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _order["items"]![-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _order["items"]![^3]);
    }

    [Fact]
    public void Enumeration_ArrayAndObject_OnlyArrayWorks()
    {
        Assert.Equal(["PEN-01", "NB-02"], _order["items"]!.Select(item => (string?)item!["sku"]));
        Assert.Equal(
            "The value is an object, not an array.",
            Assert.Throws<InvalidOperationException>(() => _order.Count()).Message);
    }

    [Fact]
    public void GetProperties_MissingValue_SaysThatItCannotBeCalled()
    {
        Assert.Equal(
            "Cannot call 'GetProperties': the value before it is null or missing. Use '?.' to get null instead.",
            Assert.Throws<InvalidOperationException>(() => _order["missing"].GetProperties()).Message);
    }

    [Fact]
    public void GetProperties_NotAnObject_Throws()
    {
        Assert.Equal(
            "The value is an array, not an object.",
            Assert.Throws<InvalidOperationException>(() => _order["items"].GetProperties()).Message);
    }

    [Fact]
    public void Conversion_FractionToInteger_Throws()
    {
        const string expected = "The number is not an integer. Use Math.Round or Math.Truncate first.";

        Assert.Equal(expected, Assert.Throws<InvalidOperationException>(() => (int)Parse("2.5")).Message);
        Assert.Equal(expected, Assert.Throws<InvalidOperationException>(() => (long)Parse("2.5")).Message);
        Assert.Equal(
            expected,
            Assert.Throws<InvalidOperationException>(
                () => (int)Parse("2.00000000000000000000000000000001")).Message);
        Assert.Throws<InvalidOperationException>(() => (int)Parse("1e-99999999999"));
        Assert.Equal(2, (int)Parse("2.0"));
        Assert.Equal(-1200, (long)Parse("-0.12e4"));
        Assert.Equal(0, (int)Parse("-0.0"));
        Assert.Throws<OverflowException>(() => (int)Parse("3000000000"));
    }

    [Fact]
    public void Conversion_Null_ThrowsExceptForString()
    {
        JsonExpressionValue? missing = null;

        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => (decimal)missing).Message);
        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => (bool)missing).Message);
        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => (double)missing).Message);
        Assert.Null((string?)missing);
    }

    [Fact]
    public void Condition_Null_ThrowsAndSuggestsDefault()
    {
        JsonExpressionValue? missing = _order["note"];

        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => missing ? 1 : 2).Message);
        Assert.Equal(
            NullError,
            Assert.Throws<InvalidOperationException>(
                () =>
                {
                    if (missing)
                    {
                        Assert.Fail("A missing value is not true.");
                    }
                }).Message);

        decimal withDefault = (missing ?? 0) + 1;

        Assert.Equal(1m, withDefault);
    }

    [Fact]
    public void Conversion_WrongKind_Throws()
    {
        Assert.Equal(
            "The value is a string, not a number.",
            Assert.Throws<InvalidOperationException>(() => (decimal)_order["status"]).Message);
        Assert.Equal(
            "The value is a number, not a string.",
            Assert.Throws<InvalidOperationException>(() => (string?)_order["total"]).Message);
        Assert.Equal(
            "The value is a string, not a boolean.",
            Assert.Throws<InvalidOperationException>(() => (bool)_order["status"]).Message);
    }

    [Fact]
    public void Conversion_FromEachType_GivesItsJson()
    {
        JsonExpressionValue[] values =
        [
            1, 2L, 3UL, 4.50m, 1.5, 0.1f, true, 'x', "text", (byte)5, (sbyte)-6, (short)-7, (ushort)8, 9u, (nint)10,
        ];

        Assert.Equal("[1,2,3,4.50,1.5,0.1,true,\"x\",\"text\",5,-6,-7,8,9,10]", Serialize(values));
    }

    [Theory]
    [InlineData("7", "2", "9", "5", "14", "3.5", "1")]
    [InlineData("1.50", "0.5", "2.00", "1.00", "0.750", "3.0", "0.00")]
    public void Arithmetic_TwoNumbers_CalculatesAsDecimal(
        string left,
        string right,
        string sum,
        string difference,
        string product,
        string quotient,
        string remainder)
    {
        JsonExpressionValue leftValue = Parse(left);
        JsonExpressionValue rightValue = Parse(right);

        Assert.Equal(
            [sum, difference, product, quotient, remainder, $"-{left}"],
            new object[]
            {
                leftValue + rightValue,
                leftValue - rightValue,
                leftValue * rightValue,
                leftValue / rightValue,
                leftValue % rightValue,
                -leftValue,
            }.Select(Serialize));
    }

    [Fact]
    public void Arithmetic_OtherNumberTypes_CalculatesAsDecimal()
    {
        Assert.Equal("24.80", Serialize(_order["total"] + 0.1f));
        Assert.Equal("25.70", Serialize(_order["total"] + 1u));
        Assert.Equal("25.70", Serialize((byte)1 + _order["total"]));
        Assert.True(_order["position"] == (ushort)1);
        Assert.True(_order["position"] < (short)2);
    }

    [Fact]
    public void Arithmetic_Null_ThrowsAndSuggestsDefault()
    {
        JsonExpressionValue? missing = _order["note"];

        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => _order["total"] + missing).Message);
        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => missing * 2).Message);
        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => -missing).Message);
        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => missing > 1).Message);
        Assert.Equal(NullError, Assert.Throws<InvalidOperationException>(() => !missing).Message);
    }

    [Fact]
    public void Plus_AnyText_JoinsText()
    {
        Assert.Equal("a24.70", (string?)("a" + _order["total"]));
        Assert.Equal("paid true", (string?)(_order["status"] + " " + _order["vip"]));
        Assert.Equal("a", (string?)("a" + _order["note"]));
        Assert.Equal("é{\"n\":\"é\"}", (string?)("é" + Parse("""{ "n": "é" }""")));
    }

    [Fact]
    public void Plus_TwoHalvesOfOneCharacter_JoinsThem()
    {
        Assert.Equal("😀", (string?)(JsonExpressionValue.FromNode(JsonValue.Create('\ud83d')) + '\ude00'));
    }

    [Theory]
    [InlineData("1.0", "1")]
    [InlineData("-0.0", "0")]
    [InlineData("1e2", "100")]
    [InlineData(LongInteger, LongInteger + ".0")]
    [InlineData("10e99999999998", "1E+99999999999")]
    [InlineData("0e99999999999", "0")]
    [InlineData("-120e-1", "-0.12e2")]
    [InlineData("\"\\u0061\"", "\"a\"")]
    [InlineData("true", "true")]
    [InlineData("false", "false")]
    [InlineData("[1.0, { \"a\": 1, \"b\": null }]", "[1, { \"b\": null, \"a\": 1.0 }]")]
    public void Equality_SameValue_IsEqualWithEqualHashCodes(string left, string right)
    {
        JsonExpressionValue leftValue = Parse(left);
        JsonExpressionValue rightValue = Parse(right);

        Assert.True(leftValue == rightValue);
        Assert.False(leftValue != rightValue);
        Assert.True(leftValue.Equals((object)rightValue));
        Assert.Equal(leftValue.GetHashCode(), rightValue.GetHashCode());
    }

    [Theory]
    [InlineData("1", "2")]
    [InlineData("1", "\"1\"")]
    [InlineData("\"a\"", "\"A\"")]
    [InlineData("[1, 2]", "[2, 1]")]
    [InlineData("true", "false")]
    [InlineData("1e99999999999", "1")]
    [InlineData("[1e99999999999]", "[1]")]
    [InlineData("1e-99999999999", "0")]
    [InlineData("1", "-1")]
    [InlineData("{ \"a\": null }", "{ \"b\": null }")]
    [InlineData("{ \"a\": 1 }", "{ \"a\": 1, \"b\": 2 }")]
    public void Equality_OtherValue_IsNotEqual(string left, string right)
    {
        Assert.False(Parse(left) == Parse(right));
        Assert.True(Parse(left) != Parse(right));
    }

    [Fact]
    public void GetHashCode_ObjectsThatDifferInOneValue_Differ()
    {
        IEnumerable<int> hashCodes = Enumerable.Range(0, 100)
            .Select(number => Parse($$"""{ "sku": "PEN", "position": {{number}} }""").GetHashCode());

        Assert.Equal(
            100,
            hashCodes
                .Distinct()
                .Count());
    }

    [Fact]
    public void Equality_NullAndDotNetValues_CompareByValue()
    {
        JsonExpressionValue? missing = null;

        Assert.True(missing == null);
        Assert.False(missing != null);
        Assert.True(missing != 5);
        Assert.True(null != _order["status"]);
        Assert.True(5 != missing);
        Assert.True(_order["status"] != null);
        Assert.True(_order["status"] == "paid");
        Assert.True(_order["total"] == 24.7);
        Assert.True(_order["status"]!.Equals("paid"));
    }

    [Theory]
    [InlineData("1", "1.5")]
    [InlineData("0", "1e-30")]
    [InlineData("-1e-30", "0")]
    [InlineData("1", "1e300")]
    [InlineData("-1e300", "-1e299")]
    [InlineData("-12", "-1.1e1")]
    [InlineData("9.99", "10")]
    [InlineData("1.2", "1.23")]
    [InlineData("0.1", "0.10000000000000000000000000000000001")]
    [InlineData(LongInteger, LongInteger + ".5")]
    [InlineData("1e99999999999", "1e100000000000")]
    [InlineData("1e-99999999999999999999", "1e99999999999999999999")]
    [InlineData("\"a\"", "\"B\"")]
    [InlineData("\"a\"", "\"A\"")]
    [InlineData("false", "true")]
    public void CompareTo_SmallerAndLarger_AreOrdered(string smaller, string larger)
    {
        JsonExpressionValue smallerValue = Parse(smaller);
        JsonExpressionValue largerValue = Parse(larger);

        Assert.True(Compare(smallerValue, largerValue) < 0);
        Assert.True(Compare(largerValue, smallerValue) > 0);
        Assert.Equal(0, Compare(smallerValue, smallerValue));
        Assert.Equal(
            [smallerValue, largerValue],
            new[] { largerValue, smallerValue }.Order(),
            ReferenceEqualityComparer.Instance);
        Assert.True(((IComparable)smallerValue).CompareTo(largerValue) < 0);
        Assert.True(((IComparable)smallerValue).CompareTo(null) > 0);
        Assert.True(((IComparable<JsonExpressionValue>)smallerValue).CompareTo(null) > 0);
    }

    [Fact]
    public void CompareTo_ExponentAtAndAboveTheLimit_WorksThenThrows()
    {
        string longestExponent = new('9', 1000);

        Assert.True(Compare(Parse($"1e{longestExponent}"), Parse($"1e-000{longestExponent}")) > 0);
        Assert.Equal(
            "The number's exponent is longer than the limit of 1,000 digits.",
            Assert.Throws<InvalidOperationException>(() => Compare(Parse($"1e{longestExponent}9"), 1)).Message);
    }

    // As in C#: the culture finds no difference to sort by, and the texts are still not the same.
    [Fact]
    public void CompareTo_TextsThatSortAsTheSame_GivesZeroForTextsThatAreNotEqual()
    {
        JsonExpressionValue first = Parse("\"\u00e9\"");
        JsonExpressionValue second = Parse("\"e\u0301\"");

        Assert.Equal(0, Compare(first, second));
        Assert.False(first == second);
    }

    [Fact]
    public void CompareTo_DifferentKinds_Throws()
    {
        Assert.Equal(
            "Cannot compare a number with a string.",
            Assert.Throws<InvalidOperationException>(() => Compare(_order["total"]!, "20")).Message);
        Assert.Equal(
            "Cannot compare an array with an array.",
            Assert.Throws<InvalidOperationException>(() => Compare(_order["items"]!, _order["items"]!)).Message);
        Assert.Throws<ArgumentException>(() => ((IComparable)_order).CompareTo("text"));
    }

    [Fact]
    public void ToString_WithoutFormat_GivesTheJsonText()
    {
        Assert.Equal("paid", _order["status"]!.ToString());
        Assert.Equal("24.70", _order["total"]!.ToString());
        Assert.Equal("true", _order["vip"]!.ToString());
        Assert.Equal("[\"é\",1.0]", Parse("[ \"é\", 1.0 ]").ToString());
        Assert.Equal(LongInteger, Format(Parse(LongInteger), null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Format_Number_UsesTheCultureGivenOrInvariant()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            Assert.Equal("24.7", Format(_order["total"]!, "F1", null));
            Assert.Equal("24.70", Format(_order["total"]!, null, null));
            Assert.Equal("24,7", Format(_order["total"]!, "F1", CultureInfo.CurrentCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("24.70", "24,70")]
    [InlineData("-0.5", "~0,5")]
    [InlineData("1000", "1000")]
    [InlineData("1.5E-400", "1,5E~400")]
    [InlineData("12345678901234567890123456789012345.5", "12345678901234567890123456789012345,5")]
    [InlineData("\"1.5-2\"", "1.5-2")]
    [InlineData("\"2026-12-22T09:30:00Z\"", "2026-12-22T09:30:00Z")]
    [InlineData("[-1.5]", "[-1.5]")]
    public void Format_WithoutFormat_WritesOnlyANumberWithTheSymbolsOfTheProvider(string json, string expected)
    {
        NumberFormatInfo numberFormatInfo = new()
        {
            NumberDecimalSeparator = ",",
            NegativeSign = "~",
        };

        Assert.Equal(expected, Format(Parse(json), null, numberFormatInfo));
    }

    private static JsonArray CreateNestedArray(int depth)
    {
        JsonArray array = [];

        for (int i = 1; i < depth; i++)
        {
            array = [array];
        }

        return array;
    }

    private static JsonExpressionValue Parse(string json)
    {
        return JsonExpressionValue.FromNode(JsonNode.Parse(json))!;
    }

    private static int Compare(JsonExpressionValue left, JsonExpressionValue right)
    {
        return ((IComparable<JsonExpressionValue>)left).CompareTo(right);
    }

    private static string Format(JsonExpressionValue value, string? format, IFormatProvider? formatProvider)
    {
        return ((IFormattable)value).ToString(format, formatProvider);
    }

    private static string? Serialize(object? value)
    {
        ResultSerializer resultSerializer = new(new CSharpExpressionLanguageOptions().MaxResultLength);

        return resultSerializer.Serialize(
            value,
            TestContext.Current.CancellationToken)?.ToJsonString(JsonOptions.Write);
    }

    internal sealed record OrderLine(string Sku, int Quantity);

    internal sealed class Tagged
    {
        public JsonExpressionValue? Tag { get; init; }
    }

    [JsonConverter(typeof(CouponConverter))]
    private sealed record Coupon(string Code);

    private sealed class CouponConverter : JsonConverter<Coupon>
    {
        public override Coupon? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            string code = reader.GetString()!;

            return code.Length == 0 ? null : new Coupon(code);
        }

        public override void Write(Utf8JsonWriter writer, Coupon value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.Code);
        }
    }
}
