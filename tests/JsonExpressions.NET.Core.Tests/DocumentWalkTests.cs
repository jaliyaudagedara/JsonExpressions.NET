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
    public void Evaluate_NestedDocument_ReplacesOnlyMarkedValues()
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

        JsonNode? result = Evaluate(document, new FakeLanguage());

        Assert.Equal(expected.ToJsonString(), result!.ToJsonString());
    }

    [Fact]
    public void Evaluate_NestedDocument_LeavesInputUnchanged()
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

        Evaluate(document, new FakeLanguage());

        Assert.Equal(JsonNode.Parse(json)!.ToJsonString(), document.ToJsonString());
    }

    [Fact]
    public void Evaluate_LiteralValue_BuildsNewNode()
    {
        JsonNode document = JsonNode.Parse(
            """
            {
                "plain": "text"
            }
            """)!;

        JsonNode? result = Evaluate(document, new FakeLanguage());

        Assert.NotSame(document["plain"], result!["plain"]);
    }

    [Fact]
    public void Evaluate_RootString_EvaluatesMarker()
    {
        JsonNode? result = Evaluate(JsonValue.Create("${{ x }}"), new FakeLanguage());

        Assert.Equal("<x>", result!.GetValue<string>());
    }

    [Fact]
    public void Evaluate_NullDocument_ReturnsNull()
    {
        FakeLanguage language = new();

        JsonNode? result = Evaluate(null, language);

        Assert.Null(result);
        Assert.Empty(language.Calls);
    }

    [Fact]
    public void Evaluate_NonStringValues_PassThrough()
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

        JsonNode? result = Evaluate(JsonNode.Parse(json), new FakeLanguage());

        Assert.Equal("""[1,2.50,12345678901234567890,true,false,null]""", result!.ToJsonString());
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
    public void Evaluate_UndecodableStringValue_ThrowsJsonExceptionWithItsPath()
    {
        JsonNode document = JsonNode.Parse(UndecodableStringValue)!;

        JsonException exception = Assert.Throws<JsonException>(() => Evaluate(document, new FakeLanguage()));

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
    public void Evaluate_UndecodablePropertyName_ThrowsJsonExceptionWithObjectPath()
    {
        JsonNode document = JsonNode.Parse(UndecodablePropertyName)!;

        JsonException exception = Assert.Throws<JsonException>(() => Evaluate(document, new FakeLanguage()));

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
    public void Evaluate_ResultAttachedToAnotherTree_IsCloned()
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

        JsonNode? result = Evaluate(document, new FakeLanguage(_ => attached));

        Assert.Equal("""{"x":{"b":1}}""", result!.ToJsonString());
        Assert.Equal("""{"a":{"b":1}}""", source.ToJsonString());
        Assert.Same(source, attached.Parent);
    }

    [Fact]
    public void Evaluate_LanguageReturnsContextNode_ResultDoesNotShareHostData()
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

        JsonNode result = evaluator.Evaluate(document, context, TestContext.Current.CancellationToken)!;

        Assert.Null(data.Parent);
        result["x"]!["b"] = 2;
        Assert.Equal("""{"b":1}""", data.ToJsonString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Evaluate_NestedAtMaxDepth_Succeeds(bool isArray)
    {
        JsonNode document = Nested(64, isArray);

        JsonNode? result = Evaluate(document, new FakeLanguage());

        Assert.True(JsonNode.DeepEquals(document, result));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Evaluate_NestedBeyondMaxDepth_ThrowsJsonException(bool isArray)
    {
        JsonNode document = Nested(65, isArray);

        JsonException exception = Assert.Throws<JsonException>(() => Evaluate(document, new FakeLanguage()));

        Assert.Equal("$" + Repeat(isArray ? "[0]" : ".a", 64), exception.Path);
        Assert.Contains("64", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_VeryDeeplyNested_ThrowsJsonException()
    {
        JsonNode document = Nested(10_000, isArray: true);

        Assert.Throws<JsonException>(() => Evaluate(document, new FakeLanguage()));
    }

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void Evaluate_ResultNestedAtMaxDepth_Succeeds(string template)
    {
        JsonNode? result = Evaluate(JsonValue.Create(template), new FakeLanguage(_ => Nested(64, isArray: true)));

        Assert.NotNull(result);
    }

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void Evaluate_ResultNestedBeyondMaxDepth_Throws(string template)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => Evaluate(JsonValue.Create(template), new FakeLanguage(_ => Nested(65, isArray: true))));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Theory]
    [InlineData(10, 54)]
    [InlineData(63, 1)]
    [InlineData(64, 0)]
    public void Evaluate_DocumentAndResultReachMaxDepth_Succeeds(int documentDepth, int resultDepth)
    {
        JsonNode? result = Evaluate(
            NestedMarker(documentDepth),
            new FakeLanguage(_ => resultDepth == 0 ? JsonValue.Create(1) : Nested(resultDepth, isArray: true)));

        Assert.NotNull(JsonNode.Parse(result!.ToJsonString()));
    }

    [Theory]
    [InlineData(10, 55)]
    [InlineData(63, 2)]
    [InlineData(64, 1)]
    public void Evaluate_DocumentAndResultPassMaxDepth_ThrowsAtTheExpression(int documentDepth, int resultDepth)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => Evaluate(NestedMarker(documentDepth), new FakeLanguage(_ => Nested(resultDepth, isArray: true))));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal("$" + Repeat("[0]", documentDepth), exception.Path);
    }

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void Evaluate_LanguageReturnsVeryDeeplyNestedContextNode_Throws(string template)
    {
        JsonNode data = Nested(10_000, isArray: true);
        ExpressionContext context = new ExpressionContext().WithData("x", data);
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(_ => data));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.Evaluate(JsonValue.Create(template), context, TestContext.Current.CancellationToken));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Evaluate_ValueWritesAsArrayOrObject_ThrowsJsonExceptionWithItsPath(bool isArray)
    {
        const string marker = "${{ 1 + 1 }}";
        JsonValue value = isArray
            ? JsonValue.Create(new List<string> { marker })!
            : JsonValue.Create(KeyValuePair.Create("a", marker))!;
        JsonArray document = [value];

        JsonException exception = Assert.Throws<JsonException>(() => Evaluate(document, new FakeLanguage()));

        Assert.Equal("$[0]", exception.Path);
        Assert.Contains("'$[0]'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("JsonSerializer.SerializeToNode", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"a":1}""")]
    [InlineData("""["${{ x }}"]""")]
    [InlineData("null")]
    public void Evaluate_CancelledTokenWithOrWithoutMarkers_ThrowsOperationCanceled(string json)
    {
        FakeLanguage language = new();
        JsonExpressionEvaluator evaluator = new(language);

        Assert.Throws<OperationCanceledException>(
            () => evaluator.Evaluate(
                JsonNode.Parse(json),
                new ExpressionContext(),
                new CancellationToken(canceled: true)));
        Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateJson(json, new ExpressionContext(), new CancellationToken(canceled: true)));
        Assert.Empty(language.Calls);
    }

    [Fact]
    public void Evaluate_ResultContainingMarker_IsNotEvaluatedAgain()
    {
        FakeLanguage language = new(_ => JsonValue.Create("${{ x }}"));

        JsonNode? result = Evaluate(JsonValue.Create("${{ y }}"), language);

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

    private static JsonNode? Evaluate(JsonNode? document, FakeLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return evaluator.Evaluate(document, new ExpressionContext(), TestContext.Current.CancellationToken);
    }

    private static JsonNode? EvaluateJson(string json)
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        return evaluator.EvaluateJson(json, new ExpressionContext(), TestContext.Current.CancellationToken);
    }
}
