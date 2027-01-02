using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class SyntaxTests
{
    private static readonly (string Value, string Expected)[] _wholeRows =
    [
        ("${{ x }}", "<x>"),
        ("${{ var a = 1; a }}", "<var a = 1; a>"),
        ("${{ `v ${n} w` }}", "<`v ${n} w`>"),
        ("${{ `}}` }}", "<`}}`>"),
        ("${{x}}", "<x>"),
        ("${{ ({a: {b: 1}}).a.b }}", "<({a: {b: 1}}).a.b>"),
        ("${{ ({a: {b: 1}}) }}", "<({a: {b: 1}})>"),
        ("${{ {a:1}.a }}", "<{a:1}.a>"),
        ("${{ '${{' }}", "<'${{'>"),
        ("${{ \"a\\\"}}\" }}", "<\"a\\\"}}\">"),
    ];

    private static readonly (string Value, string Expected)[] _interpolatedRows =
    [
        ("Hi ${{ x }}!", "Hi <x>!"),
        (" ${{ x }}", " <x>"),
        ("${{ a }} and ${{ b }}", "<a> and <b>"),
        ("x ${{ ({a:'}'}).a }} y", "x <({a:'}'}).a> y"),
        ("x ${{ ({a:'}}'}).a }} y", "x <({a:'}}'}).a> y"),
        ("Total: $${{ p }}", "Total: $<p>"),
        ("$$${{ x }}", "$$<x>"),
        ("""{"n":"${{ x }}"}""", """{"n":"<x>"}"""),
    ];

    private static readonly string[] _literalRows =
    [
        "${HOME}",
        "{{name}}",
        "$5",
        "$$",
        "a@b.com",
        "@channel",
        "123",
        "true",
        "x > 1",
        "",
    ];

    private static readonly string[] _invalidRows =
    [
        "a ${{ x",
        "a ${{ x }",
        "${{}}",
        "${{   }}",
        "a ${{ '}}",
        "${{ a } }}",
        "${{ a }; }}",
    ];

    public static TheoryData<string, string> WholeValues => [.. _wholeRows];

    public static TheoryData<string, string> InterpolatedValues => [.. _interpolatedRows];

    public static TheoryData<string> MarkedValues =>
    [
        .. _wholeRows
            .Concat(_interpolatedRows)
            .Select(row => row.Value),
    ];

    public static TheoryData<string> LiteralValues => [.. _literalRows];

    public static TheoryData<string> InvalidValues => [.. _invalidRows];

    [Theory]
    [MemberData(nameof(WholeValues))]
    [MemberData(nameof(InterpolatedValues))]
    public void EvaluateString_MarkedValue_ReplacesEachMarker(string value, string expected)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value, new FakeLanguage());

        Assert.Equal(expected, result!.GetValue<string>());
    }

    [Fact]
    public void EvaluateString_WholeValue_ReturnsLanguageNodeAsIs()
    {
        JsonNode languageResult = JsonValue.Create("text");

        JsonNode? result = TestEvaluator.EvaluateString("${{ x }}", new FakeLanguage(_ => languageResult));

        Assert.Same(languageResult, result);
    }

    [Theory]
    [MemberData(nameof(LiteralValues))]
    public void EvaluateString_LiteralValue_IsUnchangedAndNotEvaluated(string value)
    {
        FakeLanguage language = new();

        JsonNode? result = TestEvaluator.EvaluateString(value, language);

        Assert.Equal(value, result!.GetValue<string>());
        Assert.Empty(language.Calls);
    }

    [Theory]
    [InlineData("42", JsonValueKind.Number)]
    [InlineData("true", JsonValueKind.True)]
    [InlineData("null", JsonValueKind.Null)]
    public void EvaluateString_WholeValue_KeepsResultType(string languageResultJson, JsonValueKind expectedKind)
    {
        FakeLanguage language = new(_ => JsonNode.Parse(languageResultJson));

        JsonNode? result = TestEvaluator.EvaluateString("${{ n }}", language);

        Assert.Equal(expectedKind, result?.GetValueKind() ?? JsonValueKind.Null);
        Assert.Equal(languageResultJson, result?.ToJsonString() ?? "null");
    }

    [Theory]
    [InlineData("null", "[]")]
    [InlineData("true", "[true]")]
    [InlineData("""{"a":1}""", """[{"a":1}]""")]
    [InlineData("\"s\"", "[s]")]
    [InlineData("false", "[false]")]
    [InlineData("3000.5", "[3000.5]")]
    [InlineData("\"José <b> & é\"", "[José <b> & é]")]
    [InlineData("""{"name":"José <b>"}""", """[{"name":"José <b>"}]""")]
    [InlineData("""{"é":"a & b > c"}""", """[{"é":"a & b > c"}]""")]
    [InlineData(
        """
        [
            "<x>",
            "ü",
            "say \"hi\""
        ]
        """,
        """[["<x>","ü","say \"hi\""]]""")]
    public void EvaluateString_InterpolatedResult_UsesTextRules(string languageResultJson, string expected)
    {
        FakeLanguage language = new(_ => JsonNode.Parse(languageResultJson));

        JsonNode? result = TestEvaluator.EvaluateString("[${{ v }}]", language);

        Assert.Equal(expected, result!.GetValue<string>());
    }

    [Fact]
    public void EvaluateString_InterpolatedStringKindClrValues_AreInsertedWithoutQuotes()
    {
        Dictionary<string, JsonNode> results = new()
        {
            ["date"] = JsonValue.Create(new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc)),
            ["id"] = JsonValue.Create(new Guid("6f9619ff-8b86-d011-b42d-00c04fc964ff")),
            ["letter"] = JsonValue.Create('é'),
        };

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ date }} ${{ id }} ${{ letter }}",
            new FakeLanguage(expression => results[expression]));

        Assert.Equal("2026-12-21T00:00:00Z 6f9619ff-8b86-d011-b42d-00c04fc964ff é", result!.GetValue<string>());
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void EvaluateNode_InvalidSyntax_ThrowsWithPathAndWholeValue(string value)
    {
        JsonObject document = new()
        {
            ["field"] = value,
        };
        JsonExpressionEvaluator evaluator = new(new FakeLanguage());

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateNode(document, new ExpressionContext(), TestContext.Current.CancellationToken));

        Assert.Equal("$.field", exception.Path);
        Assert.Equal(value, exception.Expression);
        Assert.Null(exception.Language);
    }

    [Theory]
    [MemberData(nameof(MarkedValues))]
    [MemberData(nameof(InvalidValues))]
    public void ContainsExpression_MarkedValue_ReturnsTrue(string value)
    {
        Assert.True(JsonExpressionEvaluator.ContainsExpression(value));
    }

    [Theory]
    [MemberData(nameof(LiteralValues))]
    public void ContainsExpression_LiteralValue_ReturnsFalse(string value)
    {
        Assert.False(JsonExpressionEvaluator.ContainsExpression(value));
    }

    [Fact]
    public void ContainsExpression_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => JsonExpressionEvaluator.ContainsExpression(null!));
    }
}
