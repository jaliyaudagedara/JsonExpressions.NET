using System.Text.Json.Nodes;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// C# finds the end of a marker itself, so that a <c>}}</c> in a text or a comment ends nothing.
/// </summary>
public sealed class ExpressionEndTests
{
    private static readonly IExpressionLanguage _language = new CSharpExpressionLanguage();

    [Fact]
    public void FindExpressionEnd_StringNotClosedOnItsLine_FindsNoEnd()
    {
        Assert.Equal(-1, _language.FindExpressionEnd("\"a\n}}\" }}"));
    }

    [Theory]
    [InlineData("${{ @\"C:\\\\dir//x\" }}", "\"C:\\\\\\\\dir//x\"")]
    [InlineData("${{ \"\"\"http://x /* \"\"\" }}", "\"http://x /* \"")]
    [InlineData("${{ $\"{1} http://x {2}\" }}", "\"1 http://x 2\"")]
    [InlineData("${{ $\"{string.Concat(\"http://\", \"x\")}\" }}", "\"http://x\"")]
    [InlineData("${{ 1 /// it's\n }}", "1")]
    [InlineData("${{ 1 // it's\u0085 + 1\n }}", "2")]
    [InlineData("${{ 1 // one }}", "1")]
    [InlineData("${{ 1 /* }} */ + 1 }} and ${{ \"}}\".Length }}", "\"2 and 2\"")]
    public void Evaluate_TextOrCommentWithQuotesAndBraces_EndsTheMarkerAsCSharpReadsIt(
        string value,
        string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value);

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    // The marker then ends where its quotes and braces end, so that C# says what is wrong.
    [Fact]
    public void Evaluate_CommentNotEnded_GivesTheErrorOfCSharp()
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString("${{ 1\n  /* one }}"));

        Assert.Equal("C#", exception.Language);
        Assert.Equal("1\n  /* one", exception.Expression);
        Assert.Equal("CS1035 at 2:3: End-of-file found, '*/' expected", exception.InnerException?.Message);
    }
}
