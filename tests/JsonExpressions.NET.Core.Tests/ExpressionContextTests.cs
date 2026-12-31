using System.Text.Json;
using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ExpressionContextTests
{
    public static TheoryData<string> InvalidNames =>
    [
        "first name",
        "1a",
        "",
        "order\n",
        "a-b",
        "caf\u00E9",
    ];

    private static readonly Dictionary<string, Func<ExpressionContext, string, ExpressionContext>> _methods = new()
    {
        [nameof(ExpressionContext.WithJson)] = (context, name) => context.WithJson(name, "{}"),
        [nameof(ExpressionContext.WithNode)] = (context, name) => context.WithNode(name, new JsonObject()),
        [nameof(ExpressionContext.WithString)] = (context, name) => context.WithString(name, "John Doe"),
    };

    public static TheoryData<string> Methods => [.. _methods.Keys];

    public static MatrixTheoryData<string, string> MethodsAndInvalidNames =>
        new(_methods.Keys, InvalidNames.Select(row => row.Data));

    [Theory]
    [MemberData(nameof(MethodsAndInvalidNames))]
    public void WithOneVariable_InvalidName_Throws(string method, string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => _methods[method](new ExpressionContext(), name));

        Assert.Equal("name", exception.ParamName);
        Assert.Equal($"{NameMessages.NotValid(name)} (Parameter 'name')", exception.Message);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void WithOneVariable_NullName_Throws(string method)
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => _methods[method](new ExpressionContext(), null!));

        Assert.Equal("name", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void WithOneVariable_NameThatExists_ReplacesItInANewContext(string method)
    {
        ExpressionContext original = new ExpressionContext().WithString("order", "first");

        ExpressionContext updated = _methods[method](original, "order");

        Assert.Equal("first", original.Variables["order"]!.GetValue<string>());
        Assert.Equal(
            _methods[method](new ExpressionContext(), "order").Variables["order"]!.ToJsonString(),
            Assert.Single(updated.Variables).Value!.ToJsonString());
    }

    [Theory]
    [InlineData("""{"firstName":"John"}""")]
    [InlineData("[1,2]")]
    [InlineData("\"John Doe\"")]
    [InlineData("10.10")]
    [InlineData("1e999")]
    [InlineData("true")]
    public void WithJson_JsonText_AddsItsValue(string json)
    {
        ExpressionContext context = new ExpressionContext().WithJson("value", json);

        Assert.Equal(json, context.Variables["value"]!.ToJsonString());
    }

    [Fact]
    public void With_Null_AddsANull()
    {
        ExpressionContext context = new ExpressionContext()
            .WithJson("json", "null")
            .WithNode("node", null)
            .WithString("string", null);

        Assert.Equal(["json", "node", "string"], context.Variables.Keys.Order());
        Assert.All(context.Variables.Values, Assert.Null);
    }

    [Fact]
    public void WithJson_NullText_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => new ExpressionContext().WithJson("value", null!));

        Assert.Equal("json", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("John Doe")]
    [InlineData("""{ "a": 1, }""")]
    [InlineData("""{ "a": 1, "a": 2 }""")]
    [InlineData("""{ "\ud800": 1 }""")]
    [InlineData("{} // comment")]
    public void WithJson_TextThatIsNotStrictJson_Throws(string json)
    {
        Assert.ThrowsAny<JsonException>(() => new ExpressionContext().WithJson("value", json));
    }

    [Fact]
    public void WithNode_Node_IsNotCopied()
    {
        JsonObject order = new()
        {
            ["id"] = 1,
        };

        ExpressionContext context = new ExpressionContext().WithNode("order", order);

        Assert.Same(order, context.Variables["order"]);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Variable_NumberThatJsonDoesNotHave_Throws(double number)
    {
        ArgumentException fromDouble = Assert.Throws<ArgumentException>(
            () => new ExpressionContext().WithNode("number", number));
        ArgumentException fromFloat = Assert.Throws<ArgumentException>(
            () => new ExpressionContext().WithNode("number", (float)number));

        Assert.Equal("node", fromDouble.ParamName);
        Assert.Equal("node", fromFloat.ParamName);
        Assert.StartsWith("The variable 'number' is ", fromDouble.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithNode_NamesDifferingOnlyByCase_KeepsBoth()
    {
        ExpressionContext context = new ExpressionContext()
            .WithNode("order", 1)
            .WithNode("Order", 2);

        Assert.Equal(1, context.Variables["order"]!.GetValue<int>());
        Assert.Equal(2, context.Variables["Order"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("John Doe")]
    [InlineData("")]
    [InlineData("true")]
    [InlineData("""{ "a": 1 }""")]
    public void WithString_AnyText_StaysText(string value)
    {
        ExpressionContext context = new ExpressionContext().WithString("value", value);

        Assert.Equal(value, context.Variables["value"]!.GetValue<string>());
    }

    [Fact]
    public void WithNode_NumberBooleanOrDate_BecomesTheRightNode()
    {
        ExpressionContext context = new ExpressionContext()
            .WithNode("integer", long.MaxValue)
            .WithNode("decimal", 10.10m)
            .WithNode("double", 0.15)
            .WithNode("float", 0.1f)
            .WithNode("boolean", true)
            .WithNode("noNumber", (int?)null)
            .WithNode("date", new DateTimeOffset(2026, 12, 22, 9, 30, 0, TimeSpan.Zero));

        Assert.Equal("9223372036854775807", context.Variables["integer"]!.ToJsonString());
        Assert.Equal("10.10", context.Variables["decimal"]!.ToJsonString());
        Assert.Equal("0.15", context.Variables["double"]!.ToJsonString());
        Assert.Equal("0.1", context.Variables["float"]!.ToJsonString());
        Assert.Equal("true", context.Variables["boolean"]!.ToJsonString());
        Assert.Null(context.Variables["noNumber"]);
        Assert.Equal("\"2026-12-22T09:30:00+00:00\"", context.Variables["date"]!.ToJsonString());
    }

    [Theory]
    [InlineData("order")]
    [InlineData("_")]
    [InlineData("_1")]
    [InlineData("Order2")]
    [InlineData("order_id")]
    [InlineData("class")]
    public void IsValidName_LetterOrUnderscoreThenLettersDigitsOrUnderscores_IsTrue(string name)
    {
        Assert.True(ExpressionContext.IsValidName(name));
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void IsValidName_AnyOtherName_IsFalse(string name)
    {
        Assert.False(ExpressionContext.IsValidName(name));
    }

    [Fact]
    public void IsValidName_NullName_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => ExpressionContext.IsValidName(null!));

        Assert.Equal("name", exception.ParamName);
    }
}
