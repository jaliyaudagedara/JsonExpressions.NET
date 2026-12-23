using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class DocumentWalkTests
{
    private const string UndecodableStringValue =
        """
        {
            "a": [
                "\ud800"
            ]
        }
        """;

    private const string UndecodablePropertyName =
        """
        {
            "a": {
                "\ud800": 1
            }
        }
        """;

    [Fact]
    public void EvaluateNode_NestedDocument_ReplacesOnlyMarkedValues()
    {
        JsonNode document = JsonNode.Parse(
            """
            {
                "name": "${{ n }}",
                "plain": "text",
                "items": [
                    "a ${{ i }}",
                    1,
                    {
                        "${{ key }}": "${{ v }}"
                    }
                ]
            }
            """)!;
        JsonNode expected = JsonNode.Parse(
            """
            {
                "name": "<n>",
                "plain": "text",
                "items": [
                    "a <i>",
                    1,
                    {
                        "${{ key }}": "<v>"
                    }
                ]
            }
            """)!;

        JsonNode? result = TestEvaluator.EvaluateNode(document, new FakeLanguage());

        Assert.Equal(expected.ToJsonString(), result!.ToJsonString());
    }

    [Fact]
    public void EvaluateNode_NestedDocument_LeavesInputUnchanged()
    {
        const string json =
            """
            {
                "name": "${{ n }}",
                "items": [
                    "a ${{ i }}",
                    {
                        "v": "${{ v }}"
                    }
                ]
            }
            """;
        JsonNode document = JsonNode.Parse(json)!;

        TestEvaluator.EvaluateNode(document, new FakeLanguage());

        Assert.Equal(JsonNode.Parse(json)!.ToJsonString(), document.ToJsonString());
    }

    [Fact]
    public void EvaluateNode_LiteralValue_BuildsNewNode()
    {
        JsonNode document = JsonNode.Parse(
            """
            {
                "plain": "text"
            }
            """)!;

        JsonNode? result = TestEvaluator.EvaluateNode(document, new FakeLanguage());

        Assert.NotSame(document["plain"], result!["plain"]);
    }

    [Fact]
    public void EvaluateNode_RootString_EvaluatesMarker()
    {
        JsonNode? result = TestEvaluator.EvaluateNode(JsonValue.Create("${{ x }}"), new FakeLanguage());

        Assert.Equal("<x>", result!.GetValue<string>());
    }

    [Fact]
    public void EvaluateNode_NullDocument_ReturnsNull()
    {
        FakeLanguage language = new();

        JsonNode? result = TestEvaluator.EvaluateNode(null, language);

        Assert.Null(result);
        Assert.Empty(language.Calls);
    }

    [Fact]
    public void EvaluateNode_NonStringValues_PassThrough()
    {
        const string json =
            """
            [
                1,
                2.50,
                12345678901234567890,
                true,
                false,
                null
            ]
            """;

        JsonNode? result = TestEvaluator.EvaluateNode(JsonNode.Parse(json), new FakeLanguage());

        Assert.Equal("""[1,2.50,12345678901234567890,true,false,null]""", result!.ToJsonString());
    }

    [Fact]
    public void EvaluateJson_RootNumber_GivesNumber()
    {
        JsonNode? result = EvaluateJson("42");

        Assert.Equal(42, result!.GetValue<int>());
    }

    [Fact]
    public void EvaluateJson_RootNull_ReturnsNull()
    {
        Assert.Null(EvaluateJson("null"));
    }

    [Fact]
    public void EvaluateJson_InvalidJson_ThrowsJsonException()
    {
        Assert.ThrowsAny<JsonException>(() => EvaluateJson("""{"a":"""));
    }

    [Fact]
    public void EvaluateJson_DuplicatePropertyNames_ThrowsJsonException()
    {
        string json =
            """
            {
                "a": 1,
                "a": 2
            }
            """;

        Assert.ThrowsAny<JsonException>(() => EvaluateJson(json));
    }

    [Fact]
    public void EvaluateJson_NestedBeyondMaxDepth_ThrowsJsonException()
    {
        string json = new string('[', 65) + new string(']', 65);

        Assert.ThrowsAny<JsonException>(() => EvaluateJson(json));
    }

    [Fact]
    public void EvaluateNode_UndecodableStringValue_ThrowsJsonExceptionWithItsPath()
    {
        JsonNode document = JsonNode.Parse(UndecodableStringValue)!;

        JsonException exception = Assert.Throws<JsonException>(
            () => TestEvaluator.EvaluateNode(document, new FakeLanguage()));

        Assert.Equal("$.a[0]", exception.Path);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void EvaluateJson_UndecodableStringValue_ThrowsJsonExceptionWithItsPath()
    {
        JsonException exception = Assert.Throws<JsonException>(() => EvaluateJson(UndecodableStringValue));

        Assert.Equal("$.a[0]", exception.Path);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void EvaluateNode_UndecodablePropertyName_ThrowsJsonExceptionWithObjectPath()
    {
        JsonNode document = JsonNode.Parse(UndecodablePropertyName)!;

        JsonException exception = Assert.Throws<JsonException>(
            () => TestEvaluator.EvaluateNode(document, new FakeLanguage()));

        Assert.Equal("$.a", exception.Path);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    // The parse's duplicate-name check decodes every name and reports no location, as for a duplicate name.
    [Fact]
    public void EvaluateJson_UndecodablePropertyName_ThrowsJsonException()
    {
        JsonException exception = Assert.Throws<JsonException>(() => EvaluateJson(UndecodablePropertyName));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void EvaluateNode_ResultAttachedToAnotherTree_IsCloned()
    {
        JsonNode source = JsonNode.Parse(
            """
            {
                "a": {
                    "b": 1
                }
            }
            """)!;
        JsonNode attached = source["a"]!;
        JsonNode document = JsonNode.Parse(
            """
            {
                "x": "${{ a }}"
            }
            """)!;

        JsonNode? result = TestEvaluator.EvaluateNode(document, new FakeLanguage(_ => attached));

        Assert.Equal("""{"x":{"b":1}}""", result!.ToJsonString());
        Assert.Equal("""{"a":{"b":1}}""", source.ToJsonString());
        Assert.Same(source, attached.Parent);
    }

    [Fact]
    public void EvaluateNode_LanguageReturnsContextNode_ResultDoesNotShareHostData()
    {
        JsonNode data = JsonNode.Parse(
            """
            {
                "b": 1
            }
            """)!;
        ExpressionContext context = new ExpressionContext().WithData("a", data);
        JsonNode document = JsonNode.Parse(
            """
            {
                "x": "${{ a }}"
            }
            """)!;
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(_ => context.Data["a"]));

        JsonNode result = evaluator.EvaluateNode(document, context, TestContext.Current.CancellationToken)!;

        Assert.Null(data.Parent);
        result["x"]!["b"] = 2;
        Assert.Equal("""{"b":1}""", data.ToJsonString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EvaluateNode_NestedAtMaxDepth_Succeeds(bool isArray)
    {
        JsonNode document = Nested(64, isArray);

        JsonNode? result = TestEvaluator.EvaluateNode(document, new FakeLanguage());

        Assert.True(JsonNode.DeepEquals(document, result));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EvaluateNode_NestedBeyondMaxDepth_ThrowsJsonException(bool isArray)
    {
        JsonNode document = Nested(65, isArray);

        JsonException exception = Assert.Throws<JsonException>(
            () => TestEvaluator.EvaluateNode(document, new FakeLanguage()));

        Assert.Equal("$" + Repeat(isArray ? "[0]" : ".a", 64), exception.Path);
        Assert.Contains("64", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EvaluateNode_VeryDeeplyNested_ThrowsJsonException()
    {
        JsonNode document = Nested(10_000, isArray: true);

        Assert.Throws<JsonException>(() => TestEvaluator.EvaluateNode(document, new FakeLanguage()));
    }

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void EvaluateString_ResultNestedAtMaxDepth_Succeeds(string template)
    {
        JsonNode? result = TestEvaluator.EvaluateString(template, new FakeLanguage(_ => Nested(64, isArray: true)));

        Assert.NotNull(result);
    }

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void EvaluateString_ResultNestedBeyondMaxDepth_Throws(string template)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString(template, new FakeLanguage(_ => Nested(65, isArray: true))));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Theory]
    [InlineData(10, 54)]
    [InlineData(63, 1)]
    [InlineData(64, 0)]
    public void EvaluateNode_DocumentAndResultReachMaxDepth_Succeeds(int documentDepth, int resultDepth)
    {
        JsonNode? result = TestEvaluator.EvaluateNode(
            NestedMarker(documentDepth),
            new FakeLanguage(_ => resultDepth == 0 ? JsonValue.Create(1) : Nested(resultDepth, isArray: true)));

        Assert.NotNull(JsonNode.Parse(result!.ToJsonString()));
    }

    [Theory]
    [InlineData(10, 55)]
    [InlineData(63, 2)]
    [InlineData(64, 1)]
    public void EvaluateNode_DocumentAndResultPassMaxDepth_ThrowsAtTheExpression(int documentDepth, int resultDepth)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateNode(
                NestedMarker(documentDepth),
                new FakeLanguage(_ => Nested(resultDepth, isArray: true))));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal("$" + Repeat("[0]", documentDepth), exception.Path);
    }

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void EvaluateString_LanguageReturnsVeryDeeplyNestedContextNode_Throws(string template)
    {
        JsonNode data = Nested(10_000, isArray: true);
        ExpressionContext context = new ExpressionContext().WithData("x", data);
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(_ => data));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateString(template, context, TestContext.Current.CancellationToken));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EvaluateNode_ValueWritesAsArrayOrObject_ThrowsJsonExceptionWithItsPath(bool isArray)
    {
        const string marker = "${{ 1 + 1 }}";
        JsonValue value = isArray
            ? JsonValue.Create(new List<string> { marker })!
            : JsonValue.Create(KeyValuePair.Create("a", marker))!;
        JsonArray document = [value];

        JsonException exception = Assert.Throws<JsonException>(
            () => TestEvaluator.EvaluateNode(document, new FakeLanguage()));

        Assert.Equal("$[0]", exception.Path);
        Assert.Contains("'$[0]'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("JsonSerializer.SerializeToNode", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"a":1}""")]
    [InlineData("""["${{ x }}"]""")]
    [InlineData("null")]
    public void EvaluateNode_CancelledTokenWithOrWithoutMarkers_ThrowsOperationCanceled(string json)
    {
        FakeLanguage language = new();
        JsonExpressionEvaluator evaluator = new(language);

        Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateNode(
                JsonNode.Parse(json),
                new ExpressionContext(),
                new CancellationToken(canceled: true)));
        Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateJson(json, new ExpressionContext(), new CancellationToken(canceled: true)));
        Assert.Empty(language.Calls);
    }

    [Fact]
    public void EvaluateString_CancelledTokenWithoutMarker_ThrowsOperationCanceled()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateString("text", new ExpressionContext(), new CancellationToken(canceled: true)));
    }

    [Fact]
    public void EvaluateString_ResultContainingMarker_IsNotEvaluatedAgain()
    {
        FakeLanguage language = new(_ => JsonValue.Create("${{ x }}"));

        JsonNode? result = TestEvaluator.EvaluateString("${{ y }}", language);

        Assert.Equal("${{ x }}", result!.GetValue<string>());
        Assert.Equal(["y"], language.Calls);
    }

    // Containers nested depth deep; the innermost one is empty.
    private static JsonNode Nested(int depth, bool isArray)
    {
        JsonNode node = isArray ? new JsonArray() : new JsonObject();
        for (int level = 1; level < depth; level++)
        {
            node = isArray
                ? new JsonArray(node)
                : new JsonObject
                {
                    ["a"] = node,
                };
        }

        return node;
    }

    // A marker inside depth arrays.
    private static JsonNode NestedMarker(int depth)
    {
        JsonNode node = JsonValue.Create("${{ x }}");
        for (int level = 0; level < depth; level++)
        {
            node = new JsonArray(node);
        }

        return node;
    }

    private static string Repeat(string text, int count)
    {
        return string.Concat(Enumerable.Repeat(text, count));
    }

    private static JsonNode? EvaluateJson(string json)
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        return evaluator.EvaluateJson(json, new ExpressionContext(), TestContext.Current.CancellationToken);
    }
}
