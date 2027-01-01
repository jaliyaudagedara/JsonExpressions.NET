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

    [Fact]
    public void EvaluateJson_LanguageThrows_WrapsWithPathAndLanguage()
    {
        InvalidOperationException failure = new("secret detail");

        JsonExpressionException exception = EvaluateExpectingFailure(new FakeLanguage(exception: failure));

        Assert.Equal("$.a.b[1]", exception.Path);
        Assert.Equal("boom", exception.Expression);
        Assert.Equal("Fake", exception.Language);
        Assert.Same(failure, exception.InnerException);
        Assert.Equal(
            "The expression at '$.a.b[1]' failed in the 'Fake' language. See the inner exception for the cause.",
            exception.Message);
    }

    // The format of JsonNode.GetPath() in .NET 10. Later runtimes write some of these names differently.
    [Theory]
    [InlineData("name", "$.name")]
    [InlineData("a-b", "$.a-b")]
    [InlineData("first name", "$['first name']")]
    [InlineData("it's", "$['it's']")]
    [InlineData("a.b", "$['a.b']")]
    [InlineData("a[0]", "$['a[0]']")]
    [InlineData("a\nb", "$['a\nb']")]
    [InlineData("a\u2028b", "$['a\u2028b']")]
    public void EvaluateJson_PropertyName_IsWrittenInPathAsInNet10(string name, string expectedPath)
    {
        Assert.Equal(expectedPath, FailingPath(name));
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

    [Theory]
    [InlineData("${{ x }}")]
    [InlineData("<${{ x }}>")]
    public void EvaluateString_ResultThatJsonCannotHold_WrapsWithPathAndLanguage(string value)
    {
        FakeLanguage language = new(_ => JsonValue.Create(double.NaN));

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString(value, language));

        Assert.Equal("$", exception.Path);
        Assert.Equal("x", exception.Expression);
        Assert.Equal("Fake", exception.Language);
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Fact]
    public void ConstructorAndEvaluate_NullArgument_ThrowNamingIt()
    {
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());
        ExpressionContext expressionContext = new();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentNullException>("language", () => new JsonExpressionEvaluator(null!));
        Assert.Throws<ArgumentNullException>(
            "json",
            () => evaluator.EvaluateJson(null!, expressionContext, cancellationToken));
        Assert.Throws<ArgumentNullException>(
            "expressionContext",
            () => evaluator.EvaluateJson("1", null!, cancellationToken));
        Assert.Throws<ArgumentNullException>(
            "expressionContext",
            () => evaluator.EvaluateNode(1, null!, cancellationToken));
        Assert.Throws<ArgumentNullException>(
            "value",
            () => evaluator.EvaluateString(null!, expressionContext, cancellationToken));
        Assert.Throws<ArgumentNullException>(
            "expressionContext",
            () => evaluator.EvaluateString("x", null!, cancellationToken));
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
