using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ExpressionContextTests
{
    private static readonly ExpressionLibrary _library = ExpressionLibrary.FromText("library text");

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

    [Fact]
    public void Functions_NewContext_IsEmpty()
    {
        Assert.Empty(new ExpressionContext().Functions);
    }

    [Theory]
    [InlineData("today")]
    [InlineData("_")]
    [InlineData("Round2")]
    [InlineData("class")]
    public void WithFunction_ValidName_AddsSource(string name)
    {
        ExpressionContext context = new ExpressionContext().WithFunction(name, "() => 1");

        Assert.Single(context.Functions);
        Assert.Equal("() => 1", context.Functions[name].Source);
        Assert.Empty(context.Data);
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void WithFunction_InvalidName_Throws(string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new ExpressionContext().WithFunction(name, "() => 1"));

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith($"'{name}' is not a valid context name.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithFunction_NullName_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => new ExpressionContext().WithFunction(null!, "() => 1"));

        Assert.Equal("name", exception.ParamName);
    }

    [Fact]
    public void WithFunction_NullSource_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => new ExpressionContext().WithFunction("today", (string)null!));

        Assert.Equal("source", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void WithFunction_SourceWithoutText_Throws(string source)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new ExpressionContext().WithFunction("today", source));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void WithFunction_RepeatedName_ReplacesEarlierSourceInTheNewContextOnly()
    {
        ExpressionContext original = new ExpressionContext().WithFunction("today", "() => 1");

        ExpressionContext updated = original.WithFunction("today", "() => 2");

        Assert.Equal("() => 1", original.Functions["today"].Source);
        Assert.Equal("() => 2", Assert.Single(updated.Functions).Value.Source);
    }

    [Fact]
    public void WithFunction_NamesDifferingOnlyByCase_KeepsBoth()
    {
        ExpressionContext context = new ExpressionContext()
            .WithData("Today", 1)
            .WithFunction("today", "() => 1")
            .WithFunction("TODAY", "() => 2");

        Assert.Equal(["TODAY", "today"], context.Functions.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WithDataAndWithFunction_KeepEachOther()
    {
        JsonObject order = [];
        Dictionary<string, JsonNode?> data = new()
        {
            ["order"] = order,
        };

        ExpressionContext context = new ExpressionContext(data)
            .WithFunction("today", "() => 1")
            .WithData("customer", 2);

        Assert.Same(order, context.Data["order"]);
        Assert.Equal(2, context.Data.Count);
        Assert.Equal("() => 1", context.Functions["today"].Source);
    }

    [Fact]
    public void WithFunction_NameUsedByData_Throws()
    {
        Dictionary<string, JsonNode?> data = new()
        {
            ["order"] = null,
        };
        ExpressionContext context = new(data);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => context.WithFunction("order", "() => 1"));

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith("The context already has data named 'order'.", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("data", "function", "data")]
    [InlineData("data", "library", "data")]
    [InlineData("function", "data", "a function")]
    [InlineData("function", "library", "a function")]
    [InlineData("library", "data", "a library")]
    [InlineData("library", "function", "a library")]
    public void With_NameUsedByAnotherKind_Throws(string currentKind, string newKind, string expectedCurrent)
    {
        ExpressionContext context = Add(new ExpressionContext(), currentKind);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => Add(context, newKind));

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith(
            $"The context already has {expectedCurrent} named 'order'. Give the {newKind} another name.",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Functions_AddedInAnyOrder_AreSortedByName()
    {
        ExpressionContext context = new ExpressionContext()
            .WithFunction("b", "() => 1")
            .WithFunction("a", "() => 1")
            .WithFunction("_a", "() => 1")
            .WithFunction("B", "() => 1")
            .WithFunction("c", "() => 1");

        Assert.Equal(["B", "_a", "a", "b", "c"], context.Functions.Keys);
    }

    [Fact]
    public void Libraries_NewContext_IsEmpty()
    {
        Assert.Empty(new ExpressionContext().Libraries);
    }

    [Theory]
    [InlineData("lodash")]
    [InlineData("_")]
    [InlineData("Moment2")]
    [InlineData("class")]
    public void WithLibrary_ValidName_AddsTheInstance(string name)
    {
        ExpressionContext context = new ExpressionContext().WithLibrary(name, _library);

        Assert.Same(_library, Assert.Single(context.Libraries).Value);
        Assert.Same(_library, context.Libraries[name]);
        Assert.Empty(context.Data);
        Assert.Empty(context.Functions);
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void WithLibrary_InvalidName_Throws(string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new ExpressionContext().WithLibrary(name, _library));

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith($"'{name}' is not a valid context name.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithLibrary_NullName_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => new ExpressionContext().WithLibrary(null!, _library));

        Assert.Equal("name", exception.ParamName);
    }

    [Fact]
    public void WithLibrary_NullLibrary_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => new ExpressionContext().WithLibrary("lodash", null!));

        Assert.Equal("library", exception.ParamName);
    }

    [Fact]
    public void WithLibrary_RepeatedName_ReplacesTheLibraryInTheNewContextOnly()
    {
        ExpressionContext original = new ExpressionContext().WithLibrary("lodash", _library);
        ExpressionLibrary replacement = ExpressionLibrary.FromText("replacement");

        ExpressionContext updated = original.WithLibrary("lodash", replacement);

        Assert.Same(_library, original.Libraries["lodash"]);
        Assert.Same(replacement, Assert.Single(updated.Libraries).Value);
    }

    [Fact]
    public void WithLibrary_OneLibraryUnderTwoNames_KeepsBoth()
    {
        ExpressionContext context = new ExpressionContext()
            .WithLibrary("lodash", _library)
            .WithLibrary("_", _library);

        Assert.Same(context.Libraries["_"], context.Libraries["lodash"]);
    }

    [Fact]
    public void With_EachKind_KeepsTheOthers()
    {
        ExpressionContext context = new ExpressionContext()
            .WithLibrary("lodash", _library)
            .WithData("customer", 1)
            .WithFunction("today", "() => 1")
            .WithLibrary("moment", _library);

        Assert.Equal(["customer"], context.Data.Keys);
        Assert.Equal(["today"], context.Functions.Keys);
        Assert.Equal(["lodash", "moment"], context.Libraries.Keys);
    }

    [Fact]
    public void Libraries_AddedInAnyOrder_AreSortedByName()
    {
        ExpressionContext context = new ExpressionContext()
            .WithLibrary("b", _library)
            .WithLibrary("a", _library)
            .WithLibrary("_a", _library)
            .WithLibrary("B", _library);

        Assert.Equal(["B", "_a", "a", "b"], context.Libraries.Keys);
    }

    private static ExpressionContext Add(ExpressionContext context, string kind)
    {
        return kind switch
        {
            "data" => context.WithData("order", null),
            "function" => context.WithFunction("order", "() => 1"),
            "library" => context.WithLibrary("order", _library),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, message: null),
        };
    }
}
