using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// JavaScript finds the end of a marker itself, so that a <c>}}</c> in a text or a comment ends nothing.
/// </summary>
public sealed class ExpressionEndTests
{
    private static readonly IExpressionLanguage _language = new JavaScriptExpressionLanguage();

    // JSON reads \/ as /, so the first of these is what is left of /api\/v1/.
    [Theory]
    [InlineData("/api/v1/.test('x')")]
    [InlineData("/^http://x/.test('x')")]
    [InlineData("'x'.match(/api/(v1)/)")]
    [InlineData("/(a/)+b/.test('x')")]
    [InlineData("/api/v1/.test('x') || /b/.test('b')")]
    public void FindExpressionEnd_RegularExpressionThatEndsTooEarly_FindsNoEnd(string code)
    {
        Assert.Equal(-1, _language.FindExpressionEnd(code + " }}"));
    }

    // JavaScript then says what is wrong with the code. The slash after the marker has nothing to do with it.
    [Fact]
    public void FindExpressionEnd_WrongCodeAndASlashAfterTheMarker_FindsTheEnd()
    {
        const string code = "/\"/ + ";

        Assert.Equal(code.Length, _language.FindExpressionEnd(code + "}} /"));
    }

    [Theory]
    [InlineData("", "`${", "1", "}`")]
    [InlineData("/a/.lastIndex / ", "(", "1", ")")]
    [InlineData("", "({a:", "1", "})")]
    public void FindExpressionEnd_VeryDeepCode_FindsTheEndOnASmallStack(
        string start,
        string open,
        string middle,
        string close)
    {
        string code = start
            + string.Concat(Enumerable.Repeat(open, 100_000))
            + middle
            + string.Concat(Enumerable.Repeat(close, 100_000))
            + " ";
        int end = 0;

        Exception? exception = Workers.RunWithStack(
            256 * 1024,
            () => end = _language.FindExpressionEnd(code + "}}"));

        Assert.Null(exception);
        Assert.Equal(code.Length, end);
    }

    [Theory]
    [InlineData("${{ /https?:\\/\\//.test('http://x') ? ({a:{b:1}}).a.b : 0 }}", "1")]
    [InlineData("${{ /\\{/.test('{') }}", "true")]
    [InlineData("${{ /[//]/.test('/') }}", "true")]
    [InlineData("${{ /[/*]/.test('*') }}", "true")]
    [InlineData("${{ `x // ${ 1 /* y */ + 1 } }} z` }}", "\"x // 2 }} z\"")]
    [InlineData("${{ `x ${ [`http://y`].length }` }}", "\"x 1\"")]
    [InlineData("${{ 1 // it's\u2028 + 1 }}", "2")]
    [InlineData("${{ 1 // it's\u2029 + 1 }}", "2")]
    [InlineData("${{ 1 // one }}", "1")]
    [InlineData("${{ 1 /* }} */ + 1 }} and ${{ /}}/.test('}}') }}", "\"2 and true\"")]
    public void Evaluate_TextOrCommentWithQuotesAndBraces_EndsTheMarkerAsJavaScriptReadsIt(
        string value,
        string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value);

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    // The marker then ends where its quotes and braces end, so that JavaScript says what is wrong.
    [Fact]
    public void Evaluate_CommentNotEnded_GivesTheErrorOfJavaScript()
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString("${{ 1\n  /* one }}"));

        Assert.Equal("JavaScript", exception.Language);
        Assert.Equal("1\n  /* one", exception.Expression);
        Assert.NotNull(exception.InnerException);
    }
}
