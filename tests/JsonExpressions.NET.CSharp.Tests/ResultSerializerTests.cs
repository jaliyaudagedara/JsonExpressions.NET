using System.Collections;
using System.Dynamic;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using JsonExpressions.NET.CSharp.Values;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class ResultSerializerTests
{
    // Each puts a value one level deeper. The second argument is the level, for those that take turns.
    private static readonly Dictionary<string, Func<object?, int, object>> _containers = new()
    {
        ["array"] = (value, _) => new[] { value },
        ["list"] = (value, _) => new List<object?> { value },
        ["dictionary"] = (value, _) => ToDictionary(value),
        ["anonymous type"] = (value, _) => new
        {
            value,
        },
        ["app class"] = (value, _) => ToHolder(value),
        ["JSON data"] = (value, _) => JsonExpressionValue.FromNode(new JsonArray(ToNode(value)))!,
        ["node"] = (value, _) => new JsonArray(ToNode(value)),
        ["array and app class"] = (value, level) => level % 2 == 0 ? new[] { value } : ToHolder(value),
        ["app class and dictionary"] = (value, level) => level % 2 == 0 ? ToHolder(value) : ToDictionary(value),
    };

    private static readonly DateTime _dateTime = new(2026, 12, 22, 9, 30, 0, DateTimeKind.Utc);

    private static readonly Dictionary<string, (object? Value, string Expected)> _results = new()
    {
        ["null"] = (null, "null"),
        ["int"] = (5, "5"),
        ["decimal"] = (24.70m, "24.70"),
        ["double"] = (1e300, "1E+300"),
        ["string"] = ("é\"<", "\"é\\\"<\""),
        ["bool"] = (true, "true"),
        ["char"] = ('x', "\"x\""),
        ["DateTime"] = (_dateTime, "\"2026-12-22T09:30:00Z\""),
        ["enum"] = (DayOfWeek.Monday, "1"),
        ["bytes"] = (new byte[] { 1, 2, 3 }, "\"AQID\""),
        ["sbytes"] = (new sbyte[] { -1, 2 }, "[-1,2]"),
        ["byte enums"] = (new[] { Level.Low, Level.High }, "[0,1]"),
        ["byte enums with a converter"] = (new[] { Status.Draft, Status.Paid }, "[\"Draft\",\"Paid\"]"),
        ["JsonNode"] = (JsonNode.Parse("[1.0]"), "[1.0]"),
        ["class"] = (
            new Order
            {
                Total = JsonExpressionValue.FromNode(JsonNode.Parse("10.10")),
                Id = BigInteger.Pow(10, 30),
            },
            "{\"total\":10.10,\"Id\":1000000000000000000000000000000}"),
        ["BigInteger"] = (BigInteger.Pow(10, 30), "1000000000000000000000000000000"),
        ["dictionary"] = (new Dictionary<string, object?> { ["a"] = 1, ["b"] = null }, "{\"a\":1,\"b\":null}"),
        ["Hashtable"] = (new Hashtable { [1] = "one" }, "{\"1\":\"one\"}"),
        ["ExpandoObject"] = (CreateExpando(), "{\"a\":1}"),
        ["IReadOnlyDictionary"] = (new ReadOnlyMap<int>(1), "{\"a\":1}"),
        ["keys"] = (
            new Dictionary<object, int>
            {
                [JsonExpressionValue.FromNode(JsonNode.Parse("\"json\""))!] = 1,
                [1.5m] = 2,
                [DayOfWeek.Monday] = 3,
                [_dateTime] = 4,
                ['x'] = 5,
                [true] = 6,
                [Level.Low] = 7,
                [(Level)9] = 8,
            },
            "{\"json\":1,\"1.5\":2,\"Monday\":3,\"2026-12-22T09:30:00Z\":4,\"x\":5,\"True\":6,\"lowest\":7,\"9\":8}"),
        ["array"] = (new object?[] { 1, "a", null }, "[1,\"a\",null]"),
        ["sequence"] = (Enumerable.Range(1, 3).Where(number => number != 2), "[1,3]"),
        ["pairs"] = (
            new[] { KeyValuePair.Create("a", (object)new Func<int>(() => 1).Invoke()) },
            "[{\"Key\":\"a\",\"Value\":1}]"),
        ["anonymous"] = (
            new
            {
                name = "pen",
                Total = 24.70m,
            },
            "{\"name\":\"pen\",\"Total\":24.70}"),
    };

    private static readonly Dictionary<string, (object Value, string Expected)> _declaredItems = new()
    {
        ["array"] = (new INamed[] { new Derived() }, "[{\"Name\":\"n\"}]"),
        ["list"] = (new List<Declared> { new Derived() }, "[{\"Name\":\"n\"}]"),
        ["sequence"] = (Enumerable.Repeat<INamed>(new Derived(), 1), "[{\"Name\":\"n\"}]"),
        ["nested list"] = (new List<IEnumerable<INamed>> { new[] { new Derived() } }, "[[{\"Name\":\"n\"}]]"),
        ["dictionary"] = (new Dictionary<string, INamed> { ["a"] = new Derived() }, "{\"a\":{\"Name\":\"n\"}}"),
        ["dictionary of lists"] = (
            new Dictionary<string, IReadOnlyList<INamed>> { ["a"] = [new Derived()] },
            "{\"a\":[{\"Name\":\"n\"}]}"),
        ["IReadOnlyDictionary"] = (new ReadOnlyMap<INamed>(new Derived()), "{\"a\":{\"Name\":\"n\"}}"),
        ["pair"] = (KeyValuePair.Create<string, INamed>("a", new Derived()), "{\"Key\":\"a\",\"Value\":{\"Name\":\"n\"}}"),
        ["type discriminator"] = (
            new List<Payment> { new CardPayment() },
            "[{\"$type\":\"card\",\"LastDigits\":\"1234\",\"Amount\":24.70}]"),
        ["item that is also a list"] = (new List<INamed> { new NamedList { 1 } }, "[{\"Name\":\"list\"}]"),
        ["converter of the declared type"] = (new List<Shown> { new ShownList { 1 } }, "[\"shown\"]"),
        ["null"] = (new List<INamed?> { null }, "[null]"),
        ["object"] = (new List<object> { new Derived() }, "[{\"Hidden\":\"hidden\",\"Name\":\"n\"}]"),
    };

    public static TheoryData<string> ResultNames => [.. _results.Keys];

    public static TheoryData<string> DeclaredItemNames => [.. _declaredItems.Keys];

    [Theory]
    [MemberData(nameof(ResultNames))]
    public void Serialize_Value_GivesItsJson(string name)
    {
        (object? value, string expected) = _results[name];

        Assert.Equal(expected, Serialize(value));
    }

    [Theory]
    [MemberData(nameof(DeclaredItemNames))]
    public void Serialize_ItemsOfDeclaredType_AreWrittenByThatType(string name)
    {
        (object value, string expected) = _declaredItems[name];

        Assert.Equal(expected, Serialize(value));
    }

    [Theory]
    [InlineData("new { item = create() }", "{\"item\":{\"Name\":\"n\"}}")]
    [InlineData("new { items = createList() }", "{\"items\":[{\"Name\":\"n\"}]}")]
    [InlineData("new { item = (object)create() }", "{\"item\":{\"Hidden\":\"hidden\",\"Name\":\"n\"}}")]
    [InlineData("new { number = (IComparable)1 }", "{\"number\":{}}")]
    [InlineData("new { number = (int?)1, none = (int?)null }", "{\"number\":1,\"none\":null}")]
    [InlineData("new { groups = pages.Group(new { x = 1 }) }", "{\"groups\":[[{\"Name\":\"n\"}]]}")]
    public void Serialize_AnonymousTypeOfAnExpression_WritesItsPropertiesByTheirDeclaredType(
        string expression,
        string expected)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("pages", typeof(Pages))
            .WithFunctions("create", INamed () => new Derived())
            .WithFunctions("createList", IReadOnlyList<INamed> () => new List<Derived> { new() });

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode));
    }

    [Fact]
    public void Serialize_Function_ThrowsAndSaysToCallIt()
    {
        Assert.Equal(
            "The result is a function, which cannot be written as JSON. Add () to call it.",
            SerializeExpectingFailure(() => 1));
    }

    // The limit counts as .NET does, where a character outside the first 65,536 is two. Only a converter of an app
    // writes such a character as it is.
    [Fact]
    public void Serialize_RawTextWithCharactersOfTwoUnits_CountsBothTowardsTheLimit()
    {
        RawText text = new(string.Concat(Enumerable.Repeat("\U0001F600", 10)));

        Assert.Equal(20, text.Text.Length);
        Assert.Equal(text.Text, JsonNode.Parse(Serialize(text, 22))!.GetValue<string>());
        Assert.Equal(
            "The result is longer than the limit of 21 characters of JSON.",
            SerializeExpectingFailure(text, 21));
    }

    [Fact]
    public void Serialize_EndlessSequence_StopsAtTheLimit()
    {
        const string expected = "The result is longer than the limit of 1000 characters of JSON.";

        Assert.Equal(expected, SerializeExpectingFailure(Enumerable.Repeat("x", int.MaxValue), 1000));
        Assert.Equal(
            expected,
            SerializeExpectingFailure(new Lines { Items = Enumerable.Repeat("x", int.MaxValue) }, 1000));
    }

    [Theory]
    [InlineData("é")]
    [InlineData("日")]
    public void Serialize_TextOutsideAscii_CountsCharacters(string character)
    {
        string text = string.Concat(Enumerable.Repeat(character, 8));

        Assert.Equal($"\"{text}\"", Serialize(text, 10));
        Assert.Equal($"\"{text}\"", Serialize(JsonExpressionValue.FromNode(text), 10));
        SerializeExpectingFailure(text, 9);
        SerializeExpectingFailure(JsonExpressionValue.FromNode(text), 9);
    }

    [Fact]
    public void Serialize_TextLongerThanTheLimit_IsRefusedBeforeItIsWritten()
    {
        string text = new('x', 50_000_000);
        object[] values =
        [
            text,
            JsonValue.Create(text),
            JsonExpressionValue.FromNode(text)!,
            new JsonArray(text),
            new JsonArray(new JsonArray(text)),
            new byte[50_000_000],
            new Dictionary<string, int> { [text] = 1 },
        ];
        ResultSerializer resultSerializer = new(1000);

        foreach (object value in values)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => resultSerializer.Serialize(value, TestContext.Current.CancellationToken));

            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
            Assert.Equal("The result is longer than the limit of 1000 characters of JSON.", exception.Message);
        }
    }

    [Fact]
    public void Serialize_BytesAtTheLimit_AreWritten()
    {
        Assert.Equal("\"AQID\"", Serialize(new byte[] { 1, 2, 3 }, 6));
        SerializeExpectingFailure(new byte[] { 1, 2, 3 }, 5);
    }

    [Fact]
    public void Serialize_UnpairedSurrogate_Throws()
    {
        const string half = "\ud83d";
        object[] values =
        [
            half,
            '\ud83d',
            JsonExpressionValue.FromNode(half)!,
            JsonValue.Create(half),
            JsonValue.Create('\ud83d'),
            new JsonArray(half),
            new JsonObject { ["a"] = half },
            new JsonObject { [half] = 1 },
            new Dictionary<string, int> { [half] = 1 },
            new Dictionary<char, int> { ['\ud83d'] = 1 },
            new Order { Total = JsonExpressionValue.FromNode(half) },
            new Holder { Value = half },
        ];

        foreach (object value in values)
        {
            Assert.Equal(
                "The result holds a string with an unpaired surrogate.",
                SerializeExpectingFailure(value));
        }

        Assert.Equal("\"\\uD83D\\uDE00\uFFFD\"", Serialize("😀\uFFFD"));
    }

    [Fact]
    public void Serialize_IntegerOfManyDigits_ThrowsBeforeItIsWritten()
    {
        Assert.Equal(
            "The result holds a BigInteger that is too long to write: the limit is about 10,000 digits.",
            SerializeExpectingFailure(BigInteger.One << 50_000_000));
        Assert.Equal(
            "The result holds a BigInteger that is too long to write: the limit is about 10,000 digits.",
            SerializeExpectingFailure(
                new Typed<Dictionary<BigInteger, int>> { Value = new() { [BigInteger.One << 50_000_000] = 1 } }));
    }

    [Fact]
    public void Serialize_ObjectThatHoldsItself_Throws()
    {
        List<object> list = [];
        list.Add(list);

        Assert.Throws<InvalidOperationException>(() => Serialize(list));
        Assert.ThrowsAny<Exception>(() => Serialize(new Node()));
    }

    [Fact]
    public void Serialize_KeysWithTheSameText_Throws()
    {
        Assert.Throws<JsonException>(() => Serialize(new Dictionary<object, int> { [1] = 1, ["1"] = 2 }));
    }

    [Fact]
    public void Serialize_KeyThatIsNotText_Throws()
    {
        Assert.Equal(
            "The result holds a dictionary whose keys cannot be property names. Use text or numbers as keys.",
            SerializeExpectingFailure(new Dictionary<object, int> { [new { a = 1 }] = 1 }));
        SerializeExpectingFailure(
            new Dictionary<object, int> { [JsonExpressionValue.FromNode(JsonNode.Parse("{}"))!] = 1 });
        SerializeExpectingFailure(
            new Dictionary<object, int> { [JsonExpressionValue.FromNode(JsonNode.Parse("[]"))!] = 1 });
    }

    [Fact]
    public void Serialize_KeysThatAreDataInsideAppClass_AreWrittenAsText()
    {
        JsonNode name = JsonValue.Create("a b");

        Assert.Equal(
            "{\"Value\":{\"a b\":1}}",
            Serialize(
                new Typed<Dictionary<JsonExpressionValue, int>>
                {
                    Value = new() { [JsonExpressionValue.FromNode(name)!] = 1 },
                }));
        Assert.Equal(
            "{\"Value\":{\"a b\":1}}",
            Serialize(new Typed<Dictionary<JsonNode, int>> { Value = new() { [name] = 1 } }));
        Assert.Equal(
            "{\"Value\":{\"1000000000000000000000000000000\":1}}",
            Serialize(new Typed<Dictionary<BigInteger, int>> { Value = new() { [BigInteger.Pow(10, 30)] = 1 } }));
    }

    [Fact]
    public void Serialize_ObjectPropertyOfAppClass_WritesOtherValues()
    {
        Assert.Equal("{\"Value\":null}", Serialize(new Holder()));
        Assert.Equal("{\"Value\":{}}", Serialize(new Holder { Value = new object() }));
        Assert.Equal("{\"Value\":{\"Value\":1.50}}", Serialize(new Holder { Value = new Holder { Value = 1.50m } }));
        Assert.Equal(
            "{\"Value\":[1,\"a\",{\"b\":null}]}",
            Serialize(new Holder { Value = new object[] { 1, "a", new { b = (string?)null } } }));
        Assert.Equal(
            "{\"Declared\":{\"Name\":\"n\"},\"Keys\":{\"1\":2},\"Node\":[1.0],\"More\":[10.10],\"extra\":1.0}",
            Serialize(new Mixed()));
        Assert.Equal("{}", Serialize(new object()));

        // As System.Text.Json writes them inside a class: items by their declared type, and its own names for keys.
        Assert.Equal(
            "{\"Value\":[{\"Name\":\"n\"}]}",
            Serialize(new Holder { Value = new List<Declared> { new Derived() } }));
        Assert.Equal(
            "{\"Value\":{\"True\":1}}",
            Serialize(new Holder { Value = new Dictionary<bool, int> { [true] = 1 } }));
    }

    public static TheoryData<string, object> ValuesThatSystemTextJsonWrites => new()
    {
        { "subclass with a name", new CardPayment() },
        { "base class with names", new Payment() },
        { "subclass with a name as an object", new List<object> { new CardPayment() } },
        { "subclass with a name as a value", new Dictionary<string, object> { ["a"] = new CardPayment() } },
        { "subclass with a name inside a class", new Typed<object> { Value = new CardPayment() } },
        { "subclass with a name as its own type", new List<CardPayment> { new() } },
        { "class with a name in an interface", new Circle() },
        { "name of the nearest interface", new Square() },
        { "names in two interfaces", new Label() },
        { "names in an interface and a base class", new LabelPayment() },
        { "struct with a name in an interface", new Money() },
        { "nullable struct with a name in an interface", new List<Money?> { new Money(), null } },
        { "list with a name", new NamedNumbers { 1 } },
        { "list with a name in a list", new List<Numbers> { new NamedNumbers { 1 } } },
        { "list with a name inside a class", new Typed<object> { Value = new NamedNumbers { 1 } } },
        { "list with a name in an interface inside a class", new Typed<object> { Value = new ShapeList { 1 } } },
        { "dictionary with a name", new NamedCounts { ["a"] = 1 } },
        { "interfaces of .NET", new List<IComparable> { 1, "a", 'a', 24.70m, new DateOnly(2026, 12, 22) } },
        { "disposable object", new Dictionary<string, IDisposable> { ["a"] = new MemoryStream() } },
        { "nullable values", new List<char?> { 'a', null } },
        { "text as characters", new Typed<IEnumerable<char>> { Value = "ab" } },
        { "list of texts as characters", new List<IEnumerable<char>> { "ab" } },
        { "list of bytes as numbers", new List<IEnumerable<byte>> { new byte[] { 1, 2 } } },
        {
            "dictionary as pairs",
            new List<IEnumerable<KeyValuePair<string, int>>> { new Dictionary<string, int> { ["a"] = 1 } }
        },
        {
            "dictionary as an interface",
            new List<IReadOnlyDictionary<string, int>> { new Dictionary<string, int> { ["a"] = 1 } }
        },
        { "array of arrays", new[] { new[] { 1, 2 }, [3, 4] } },
        { "bool keys", new Dictionary<bool, int> { [true] = 1 } },
        { "date keys", new Dictionary<DateOnly, int> { [new DateOnly(2026, 12, 22)] = 1 } },
        { "number keys", new Dictionary<decimal, int> { [1.50m] = 1 } },
        { "tuple", (1, "a") },
        { "tuple class", Tuple.Create(1, "a") },
        { "tuple inside a class", new Typed<(int, string)> { Value = (1, "a") } },
        { "task", Task.FromResult(1) },
        { "task inside a class", new Typed<Task<int>> { Value = Task.FromResult(1) } },
        { "exception", new FormatException("No stock") },
    };

    [Theory]
    [MemberData(nameof(ValuesThatSystemTextJsonWrites), DisableDiscoveryEnumeration = true)]
    public void Serialize_ValueThatSystemTextJsonWrites_GivesTheSameJson(string kind, object value)
    {
        Assert.NotEmpty(kind);
        Assert.Equal(JsonSerializer.Serialize(value), Serialize(value));
    }

    public static TheoryData<string, object> ValuesThatSystemTextJsonRefuses => new()
    {
        { "not a number", double.NaN },
        { "infinity in a list", new List<object> { float.PositiveInfinity } },
        { "function in a list", new List<object> { () => 1 } },
        { "function inside a class", new Holder { Value = () => 1 } },
    };

    [Theory]
    [MemberData(nameof(ValuesThatSystemTextJsonRefuses), DisableDiscoveryEnumeration = true)]
    public void Serialize_ValueThatSystemTextJsonRefuses_ThrowsTheSameException(string kind, object value)
    {
        Exception? expected = Record.Exception(() => JsonSerializer.Serialize(value));

        Assert.NotEmpty(kind);
        Assert.IsType(expected!.GetType(), Record.Exception(() => Serialize(value)));
    }

    [Theory]
    [InlineData("new int[,] { { 1, 2 }, { 3, 4 } }")]
    [InlineData("new { rows = new int[1, 1] }")]
    public void Evaluate_ArrayWithSeveralDimensions_ThrowsAsSystemTextJsonDoes(string expression)
    {
        TestEvaluator.EvaluateExpectingFailure<NotSupportedException>(expression);
    }

    [Fact]
    public void Serialize_SubclassWithoutNameInItsBaseClass_ThrowsAsSystemTextJsonDoes()
    {
        Assert.Throws<NotSupportedException>(() => Serialize(new CashPayment()));
    }

    public static TheoryData<string> Containers => [.. _containers.Keys];

    // 64 levels is the deepest that a document can be, whatever the levels are made of and whatever is inside.
    [Theory]
    [MemberData(nameof(Containers))]
    public void Serialize_ValueAtTheDepthLimit_IsWrittenAndOneLevelDeeperFails(string container)
    {
        foreach (object? value in new object?[] { 1, "a", null, 1.5m, true })
        {
            string written = Serialize(Nest(value, 64, _containers[container]));
            object? tooDeep = Nest(value, 65, _containers[container]);

            Assert.Equal(64, written.Count(character => character is '[' or '{'));
            Assert.ThrowsAny<Exception>(() => Serialize(tooDeep));
        }
    }

    [Fact]
    public void Serialize_ObjectPropertyOfAppClass_KeepsTheLimits()
    {
        Holder self = new();
        self.Value = self;
        Holder nested = new();
        for (int level = 1; level < 64; level++)
        {
            nested = new Holder { Value = nested };
        }

        Assert.Throws<JsonException>(() => Serialize(self));
        Assert.NotNull(Serialize(nested));
        Assert.Throws<JsonException>(() => Serialize(new Holder { Value = nested }));
        Assert.Equal(
            "The result is longer than the limit of 1000 characters of JSON.",
            SerializeExpectingFailure(new Holder { Value = Enumerable.Repeat("x", int.MaxValue) }, 1000));
    }

    [Fact]
    public void Serialize_SequenceWithItsOwnConverter_UsesIt()
    {
        Assert.Equal("\"1-2\"", Serialize(new Span()));
        Assert.Equal("[\"1-2\"]", Serialize(new[] { new Span() }));
    }

    // An expression makes the anonymous types here. Those of this test project are types of the app.
    [Theory]
    [InlineData("pages.Create(1)", "{\"items\":[1]}")]
    [InlineData("pages.Create(new { x = 1 })", "{\"items\":[{\"x\":1}]}")]
    [InlineData("new { page = pages.Create(new { x = 1 }) }", "{\"page\":{\"items\":[{\"x\":1}]}}")]
    [InlineData("new holder { Value = pages.Create(new { x = 1 }) }", "{\"Value\":{\"items\":[{\"x\":1}]}}")]
    [InlineData("new { page = pages.CreateList(new { x = 1 }) }", "{\"page\":{\"First\":{\"x\":1}}}")]
    [InlineData("pages.CreateLabel(1)", "\"label\"")]
    [InlineData("pages.CreateLabel(new { x = 1 })", "\"label\"")]
    [InlineData("new Dictionary<object, int> { [pages.CreateLabel(1)] = 1 }", "{\"label\":1}")]
    [InlineData("new Dictionary<object, int> { [pages.CreateLabel(new { x = 1 })] = 1 }", "{\"label\":1}")]
    public void Serialize_GenericAppClassOfAnAnonymousType_FollowsItsAttributes(string expression, string expected)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("holder", typeof(Holder))
            .WithLibraries("pages", typeof(Pages));

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode));
    }

    [Fact]
    public void Serialize_TokenCancelledDuringSequence_Throws()
    {
        using CancellationTokenSource cancellationTokenSource = new();
        int items = 0;
        IEnumerable<int> sequence = Enumerable.Range(1, 1000)
            .Select(number =>
            {
                items++;

                if (number == 10)
                {
                    cancellationTokenSource.Cancel();
                }

                return number;
            });

        Assert.Throws<OperationCanceledException>(
            () => new ResultSerializer(1000).Serialize(sequence, cancellationTokenSource.Token));
        Assert.Equal(10, items);
    }

    private static ExpandoObject CreateExpando()
    {
        ExpandoObject expando = new();
        ((IDictionary<string, object?>)expando)["a"] = 1;

        return expando;
    }

    private static string Serialize(object? value, int? maxLength = null)
    {
        ResultSerializer resultSerializer = new(maxLength ?? new CSharpExpressionLanguageOptions().MaxResultLength);
        JsonNode? result = resultSerializer.Serialize(value, TestContext.Current.CancellationToken);

        return result?.ToJsonString(JsonOptions.Write) ?? "null";
    }

    private static object? Nest(object? value, int levels, Func<object?, int, object> container)
    {
        object? nested = value;
        for (int level = 0; level < levels; level++)
        {
            nested = container(nested, level);
        }

        return nested;
    }

    private static Holder ToHolder(object? value)
    {
        return new Holder
        {
            Value = value,
        };
    }

    private static Dictionary<string, object?> ToDictionary(object? value)
    {
        return new Dictionary<string, object?>
        {
            ["a"] = value,
        };
    }

    private static JsonNode? ToNode(object? value)
    {
        return value switch
        {
            JsonExpressionValue data => data.Node.DeepClone(),
            JsonNode node => node,
            _ => JsonSerializer.SerializeToNode(value),
        };
    }

    private static string SerializeExpectingFailure(object? value, int? maxLength = null)
    {
        return Assert.Throws<InvalidOperationException>(() => Serialize(value, maxLength)).Message;
    }

    public enum Level : byte
    {
        [JsonStringEnumMemberName("lowest")]
        Low,
        High,
    }

    [JsonConverter(typeof(JsonStringEnumConverter<Status>))]
    public enum Status : byte
    {
        Draft,
        Paid,
    }

    public sealed class Order
    {
        [JsonPropertyName("total")]
        public JsonExpressionValue? Total { get; init; }

        public BigInteger Id { get; init; }
    }

    public sealed class Holder
    {
        public object? Value { get; set; }
    }

    public sealed class Typed<T>
    {
        public T? Value { get; set; }
    }

    public static class Pages
    {
        public static Page<T> Create<T>(T item)
        {
            return new Page<T>
            {
                Items = [item],
            };
        }

        public static IPage<T> CreateList<T>(T item)
        {
            return new PageList<T>
            {
                item,
            };
        }

        public static IEnumerable<IGrouping<TKey, INamed>> Group<TKey>(TKey key)
        {
            return new[] { new Derived() }.GroupBy(_ => key);
        }

        public static Label<T> CreateLabel<T>(T value)
        {
            return new Label<T>
            {
                Value = value,
            };
        }
    }

    public sealed class Page<T>
    {
        [JsonPropertyName("items")]
        public List<T> Items { get; init; } = [];

        [JsonIgnore]
        public string Token => "hidden";
    }

    public interface IPage<T>
    {
        T First { get; }
    }

    public sealed class PageList<T> : List<T>, IPage<T>
    {
        public T First => this[0];
    }

    [JsonConverter(typeof(LabelConverter))]
    public sealed class Label<T>
    {
        public T? Value { get; init; }
    }

    public sealed class LabelConverter : JsonConverter<object>
    {
        public override bool CanConvert(Type typeToConvert)
        {
            return true;
        }

        public override object Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotSupportedException();
        }

        public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
        {
            writer.WriteStringValue("label");
        }
    }

    public interface INamed
    {
        string Name { get; }
    }

    public class Declared : INamed
    {
        public string Name { get; } = "n";
    }

    public sealed class Derived : Declared
    {
        public string Hidden { get; } = "hidden";
    }

    public sealed class NamedList : List<int>, INamed
    {
        public string Name => "list";
    }

    public sealed class CashPayment : Payment;

    [JsonDerivedType(typeof(Square), "polygon")]
    [JsonDerivedType(typeof(Label), "label")]
    public interface IPolygon
    {
        int Sides { get; }
    }

    [JsonDerivedType(typeof(Square), "regular")]
    public interface IRegularPolygon : IPolygon;

    public sealed class Square : IRegularPolygon
    {
        public int Sides { get; } = 4;
    }

    // Two interfaces that are not related. Only one of them knows the class.
    public sealed class Label : IPolygon, IShape
    {
        public int Id { get; } = 2;

        public int Sides { get; } = 4;
    }

    public sealed class LabelPayment : Payment, IShape
    {
        public int Id { get; } = 3;
    }

    [JsonDerivedType(typeof(Money), "money")]
    public interface IMoney
    {
        decimal Amount { get; }
    }

    public readonly struct Money : IMoney
    {
        public Money()
        {
        }

        public decimal Amount { get; } = 5;
    }

    [JsonDerivedType(typeof(NamedNumbers), "numbers")]
    public class Numbers : List<int>;

    public sealed class NamedNumbers : Numbers;

    [JsonDerivedType(typeof(NamedCounts), "counts")]
    public class Counts : Dictionary<string, int>;

    public sealed class NamedCounts : Counts;

    [JsonDerivedType(typeof(Circle), "circle")]
    [JsonDerivedType(typeof(ShapeList), "list")]
    public interface IShape
    {
        int Id { get; }
    }

    public sealed class ShapeList : List<int>, IShape
    {
        public int Id { get; } = 4;
    }

    public sealed class Circle : IShape
    {
        public int Id { get; } = 1;

        public int Radius { get; } = 7;
    }

    [JsonDerivedType(typeof(CardPayment), "card")]
    public class Payment
    {
        public decimal Amount { get; } = 24.70m;
    }

    public sealed class CardPayment : Payment
    {
        public string LastDigits { get; } = "1234";
    }

    [JsonConverter(typeof(ShownConverter))]
    public class Shown : List<int>;

    public sealed class ShownList : Shown;

    public sealed class ShownConverter : JsonConverter<Shown>
    {
        public override Shown Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotSupportedException();
        }

        public override void Write(Utf8JsonWriter writer, Shown value, JsonSerializerOptions options)
        {
            writer.WriteStringValue("shown");
        }
    }

    public sealed class Mixed
    {
        public Declared Declared { get; } = new Derived();

        public Dictionary<object, int> Keys { get; } = new() { [1] = 2 };

        public JsonNode? Node { get; } = JsonNode.Parse("[1.0]");

        public List<object> More { get; } = [JsonExpressionValue.FromNode(JsonNode.Parse("10.10"))!];

        [JsonExtensionData]
        public Dictionary<string, object> Extension { get; } = new() { ["extra"] = 1.0m };
    }

    [JsonConverter(typeof(SpanConverter))]
    public sealed class Span : IEnumerable<int>
    {
        public IEnumerator<int> GetEnumerator()
        {
            return Enumerable.Range(1, 2).GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    public sealed class SpanConverter : JsonConverter<Span>
    {
        public override Span Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotSupportedException();
        }

        public override void Write(Utf8JsonWriter writer, Span value, JsonSerializerOptions options)
        {
            writer.WriteStringValue("1-2");
        }
    }

    public sealed class Lines
    {
        public IEnumerable<string> Items { get; init; } = [];
    }

    public sealed class Node
    {
        public Node Self => this;
    }

    private sealed class ReadOnlyMap<T>(T item) : IReadOnlyDictionary<string, T>
    {
        public int Count => 1;

        public IEnumerable<string> Keys => ["a"];

        public IEnumerable<T> Values => [item];

        public T this[string key] => item;

        public bool ContainsKey(string key)
        {
            return key == "a";
        }

        public bool TryGetValue(string key, out T value)
        {
            value = item;

            return key == "a";
        }

        public IEnumerator<KeyValuePair<string, T>> GetEnumerator()
        {
            yield return KeyValuePair.Create("a", item);
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    [JsonConverter(typeof(RawTextConverter))]
    private sealed class RawText(string text)
    {
        public string Text => text;
    }

    private sealed class RawTextConverter : JsonConverter<RawText>
    {
        public override RawText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotSupportedException();
        }

        public override void Write(Utf8JsonWriter writer, RawText value, JsonSerializerOptions options)
        {
            writer.WriteRawValue($"\"{value.Text}\"");
        }
    }
}
