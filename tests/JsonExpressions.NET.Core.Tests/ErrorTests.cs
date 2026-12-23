using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ErrorTests
{
    private const string Document =
        """
        {
            "a": {
                "b": [
                    "text",
                    "${{ boom }}"
                ]
            }
        }
        """;

    private const string InterpolatedDocument =
        """
        {
            "a": "a ${{ data.s }}"
        }
        """;

    [Fact]
    public void EvaluateJson_LanguageThrows_WrapsWithPathAndLanguage()
    {
        InvalidOperationException failure = new("secret detail");

        JsonExpressionException exception = EvaluateExpectingFailure(new FakeLanguage(exception: failure));

        Assert.Equal("$.a.b[1]", exception.Path);
        Assert.Equal("boom", exception.Expression);
        Assert.Equal("Fake", exception.Language);
        Assert.Same(failure, exception.InnerException);
    }

    [Fact]
    public void EvaluateJson_LanguageThrows_MessageNamesPathAndLanguageOnly()
    {
        JsonExpressionException exception = EvaluateExpectingFailure(
            new FakeLanguage(exception: new InvalidOperationException("secret detail")));

        Assert.Contains("$.a.b[1]", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Fake", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret detail", exception.Message, StringComparison.Ordinal);
    }

    // The format of JsonNode.GetPath() in .NET 10. Later runtimes write some of these names differently.
    [Theory]
    [InlineData("name", "$.name")]
    [InlineData("", "$.")]
    [InlineData("1", "$.1")]
    [InlineData("a-b", "$.a-b")]
    [InlineData("$a", "$.$a")]
    [InlineData("\v", "$.\v")]
    [InlineData("first name", "$['first name']")]
    [InlineData("it's", "$['it's']")]
    [InlineData("a\\b", "$['a\\b']")]
    public void EvaluateJson_PropertyName_IsWrittenInPathAsInNet10(string name, string expectedPath)
    {
        Assert.Equal(expectedPath, FailingPath(name));
    }

    [Fact]
    public void EvaluateJson_PropertyNameWithSpecialCharacter_IsBracketedInPath()
    {
        Assert.All(
            " \"'()./[\\]\b\t\n\f\r\u0085\u2028\u2029",
            character => Assert.Equal($"$['a{character}b']", FailingPath($"a{character}b")));
    }

    [Fact]
    public void EvaluateNode_NodeInsideLargerTree_PathStartsAtThatNode()
    {
        JsonNode tree = JsonNode.Parse(Document)!;
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(exception: new InvalidOperationException()));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateNode(tree["a"], new ExpressionContext(), TestContext.Current.CancellationToken));

        Assert.Equal("$.b[1]", exception.Path);
    }

    [Fact]
    public void EvaluateJson_LanguageThrowsCancellationWithoutCancel_IsWrapped()
    {
        OperationCanceledException failure = new();

        JsonExpressionException exception = EvaluateExpectingFailure(new FakeLanguage(exception: failure));

        Assert.Same(failure, exception.InnerException);
    }

    [Fact]
    public void EvaluateJson_LanguageRunsOutOfMemory_IsNotWrapped()
    {
        InsufficientMemoryException failure = new();
        JsonExpressionEvaluator evaluator = new(new FakeLanguage(exception: failure));

        InsufficientMemoryException exception = Assert.Throws<InsufficientMemoryException>(
            () => evaluator.EvaluateJson(Document, new ExpressionContext(), TestContext.Current.CancellationToken));

        Assert.Same(failure, exception);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_LanguageWithoutName_Throws(string? name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new JsonExpressionEvaluator(new FakeLanguage(name: name)));

        Assert.Equal("language", exception.ParamName);
    }

    [Fact]
    public void EvaluateJson_WholeValueResultCannotBeWritten_WrapsWithPathAndLanguage()
    {
        JsonExpressionException exception = EvaluateExpectingFailure(
            new FakeLanguage(_ => JsonValue.Create(double.NaN)));

        Assert.Equal("$.a.b[1]", exception.Path);
        Assert.Equal("Fake", exception.Language);
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Fact]
    public void EvaluateJson_InterpolatedResultCannotBeWritten_WrapsWithPathAndLanguage()
    {
        JsonExpressionException exception = EvaluateExpectingFailure(
            new FakeLanguage(_ => JsonValue.Create(double.NaN)),
            InterpolatedDocument);

        Assert.Equal("$.a", exception.Path);
        Assert.Equal("data.s", exception.Expression);
        Assert.Equal("Fake", exception.Language);
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void EvaluateString_ResultCannotBeDecoded_WrapsWithPathAndLanguage(string template)
    {
        FakeLanguage language = new(_ => JsonNode.Parse("\"\\ud800\""));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString(template, language));

        Assert.Equal("$", exception.Path);
        Assert.Equal("Fake", exception.Language);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Constructor_NullLanguage_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new JsonExpressionEvaluator(null!));
    }

    [Fact]
    public void EvaluateNode_NullContext_Throws()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        Assert.Throws<ArgumentNullException>(
            () => evaluator.EvaluateNode(JsonValue.Create("x"), null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void EvaluateJson_NullContext_Throws()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        Assert.Throws<ArgumentNullException>(
            () => evaluator.EvaluateJson("1", null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void EvaluateJson_NullJson_Throws()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        Assert.Throws<ArgumentNullException>(
            () => evaluator.EvaluateJson(null!, new ExpressionContext(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void EvaluateString_NullValue_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => TestEvaluator.EvaluateString(null!, new FakeLanguage()));
    }

    [Fact]
    public void EvaluateString_NullContext_Throws()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => evaluator.EvaluateString("x", null!, TestContext.Current.CancellationToken));

        Assert.Equal("context", exception.ParamName);
    }

    private static string FailingPath(string propertyName)
    {
        JsonObject document = new()
        {
            [propertyName] = "${{ boom }}",
        };
        FakeLanguage language = new(exception: new InvalidOperationException());

        return EvaluateExpectingFailure(language, document.ToJsonString()).Path;
    }

    private static JsonExpressionException EvaluateExpectingFailure(
        FakeLanguage language,
        string json = Document)
    {
        JsonExpressionEvaluator evaluator = new(language);

        return Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateJson(json, new ExpressionContext(), TestContext.Current.CancellationToken));
    }
}
