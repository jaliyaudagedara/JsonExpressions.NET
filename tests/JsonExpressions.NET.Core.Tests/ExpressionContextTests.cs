using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ExpressionContextTests
{
    public static TheoryData<string> InvalidNames =>
    [
        "first name",
        "1a",
        "",
        "data\n",
        "a-b",
        "caf\u00E9",
    ];

    [Fact]
    public void Constructor_Dictionary_AddsEachEntry()
    {
        Dictionary<string, JsonNode?> data = new()
        {
            ["order"] = 1,
            ["customer"] = null,
        };

        ExpressionContext context = new(data);

        Assert.Equal(2, context.Data.Count);
        Assert.Equal(1, context.Data["order"]!.GetValue<int>());
        Assert.Null(context.Data["customer"]);
    }

    [Fact]
    public void Constructor_JsonObject_AddsEachPropertyAsName()
    {
        JsonObject order = JsonNode.Parse(
            """
            {
                "id": 1,
                "note": null
            }
            """)!.AsObject();

        ExpressionContext context = new(order);

        Assert.Equal(["id", "note"], context.Data.Keys.Order(StringComparer.Ordinal));
        Assert.Same(order["id"], context.Data["id"]);
    }

    [Fact]
    public void Constructor_EmptyData_GivesEmptyContext()
    {
        ExpressionContext context = new(new Dictionary<string, JsonNode?>());

        Assert.Empty(context.Data);
    }

    [Fact]
    public void Constructor_NullData_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new ExpressionContext(null!));

        Assert.Equal("data", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void Constructor_InvalidName_Throws(string name)
    {
        Dictionary<string, JsonNode?> data = new()
        {
            ["order"] = 1,
            [name] = 2,
        };

        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ExpressionContext(data));

        Assert.Equal("data", exception.ParamName);
        Assert.StartsWith($"'{name}' is not a valid context name.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_NullName_Throws()
    {
        KeyValuePair<string, JsonNode?>[] data = [new(null!, 1)];

        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ExpressionContext(data));

        Assert.Equal("data", exception.ParamName);
        Assert.StartsWith("A context name cannot be null.", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_DuplicateName_Throws(bool sameNode)
    {
        JsonNode first = 1;
        JsonNode second = sameNode ? first : 2;
        KeyValuePair<string, JsonNode?>[] data = [new("order", first), new("order", second)];

        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ExpressionContext(data));

        Assert.Equal("data", exception.ParamName);
        Assert.Contains("'order'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_JsonObjectWithRepeatedProperty_Throws()
    {
        JsonObject order = JsonNode.Parse(
            """
            {
                "id": 1,
                "id": 2
            }
            """)!.AsObject();

        Assert.Throws<ArgumentException>(() => new ExpressionContext(order));
    }

    [Fact]
    public void Constructor_NamesDifferingOnlyByCase_KeepsBoth()
    {
        Dictionary<string, JsonNode?> data = new()
        {
            ["order"] = 1,
            ["Order"] = 2,
        };

        ExpressionContext context = new(data);

        Assert.Equal(1, context.Data["order"]!.GetValue<int>());
        Assert.Equal(2, context.Data["Order"]!.GetValue<int>());
    }

    [Fact]
    public void Constructor_SourceChangedLater_KeepsOriginalEntries()
    {
        Dictionary<string, JsonNode?> data = new()
        {
            ["order"] = 1,
        };
        ExpressionContext context = new(data);

        data["order"] = 2;
        data["customer"] = 3;

        Assert.Single(context.Data);
        Assert.Equal(1, context.Data["order"]!.GetValue<int>());
    }

    [Fact]
    public void Constructor_Node_IsKeptByReference()
    {
        JsonObject order = [];
        Dictionary<string, JsonNode?> data = new()
        {
            ["order"] = order,
        };

        ExpressionContext context = new(data);

        Assert.Same(order, context.Data["order"]);
    }

    [Theory]
    [InlineData("data")]
    [InlineData("_")]
    [InlineData("Order2")]
    [InlineData("class")]
    public void WithData_ValidName_AddsData(string name)
    {
        ExpressionContext context = new ExpressionContext().WithData(name, 1);

        Assert.True(context.Data.ContainsKey(name));
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void WithData_InvalidName_Throws(string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new ExpressionContext().WithData(name, 1));

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith($"'{name}' is not a valid context name.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithData_NullName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ExpressionContext().WithData(null!, 1));
    }

    [Fact]
    public void WithData_NullValue_IsStored()
    {
        ExpressionContext context = new ExpressionContext().WithData("data", null);

        Assert.Null(context.Data["data"]);
    }

    [Fact]
    public void WithData_RepeatedName_ReplacesEarlierValue()
    {
        ExpressionContext context = new ExpressionContext()
            .WithData("data", 1)
            .WithData("data", 2);

        Assert.Single(context.Data);
        Assert.Equal(2, context.Data["data"]!.GetValue<int>());
    }

    [Fact]
    public void WithData_ReturnsNewInstance_LeavesOriginalUnchanged()
    {
        ExpressionContext original = new();

        ExpressionContext updated = original.WithData("data", JsonValue.Create(1));

        Assert.NotSame(original, updated);
        Assert.Empty(original.Data);
    }

    [Fact]
    public void WithData_ReplacedNameOnPopulatedContext_LeavesOriginalUnchanged()
    {
        ExpressionContext original = new ExpressionContext()
            .WithData("order", 1)
            .WithData("customer", 2);

        ExpressionContext updated = original.WithData("order", 3);

        Assert.Equal(1, original.Data["order"]!.GetValue<int>());
        Assert.Equal(3, updated.Data["order"]!.GetValue<int>());
        Assert.Same(original.Data["customer"], updated.Data["customer"]);
    }

    [Fact]
    public void Data_LookupIsCaseSensitive()
    {
        ExpressionContext context = new ExpressionContext().WithData("data", 1);

        Assert.False(context.Data.ContainsKey("Data"));
    }
}
