using System.Text.Json;
using System.Text.Json.Nodes;
using Jint.Runtime;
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
    [InlineData("/(a/)+b/.test('x')")]
    [InlineData("/api/v1/.test('x') || /b/.test('b')")]
    public void FindExpressionEnd_RegularExpressionThatEndsTooEarly_FindsNoEnd(string code)
    {
        Assert.Equal(-1, _language.FindExpressionEnd(code + " }}"));
    }

    // Programs write </ as <\/ for HTML, so it does not say that a person typed the code. A regular expression that
    // would end at that slash is still read as it is written.
    [Theory]
    [InlineData("""text.split('\\n').join('/') + '<\/p>'""", "one/two</p>")]
    [InlineData("""text.replace(/\\n/g, ' / ') + '<\/p>'""", "one / two</p>")]
    [InlineData("""text.replace(/\n/g, '<\/b>')""", "one</b>two")]
    [InlineData("""'a<\/b>c'.replace(/<\/b>/g, '-')""", "a-c")]
    [InlineData("""'a<\/b>c'.split(/<\/b>/).join('/')""", "a/c")]
    [InlineData("""'a</i>c'.replace(/<\/i/g, '')""", "a>c")]
    [InlineData("""'a</i>c'.replace(/<\/i/i, '')""", "a>c")]
    [InlineData("""'a</b>c'.replace(/<\/(b)/g, '-$1')""", "a-b>c")]
    [InlineData("""'a</b>c'.replace(/<\/[b]/g, '')""", "a>c")]
    [InlineData("""'a<//i>c'.replace(/<\/+i/g, '')""", "a>c")]
    [InlineData("""'a<i>c'.replace(/<\/g, '-') + '/'""", "a-i>c/")]
    [InlineData("""'a</i>c'.replace(/<\/i|b/g, '')""", "a>c")]
    [InlineData("""/<\/i>/.test('a') || /<\/s>/.test('</s>') ? 'b' : 'c'""", "b")]
    [InlineData("""/<\/?i>/.test('a') || /<\/s>/.test('</s>') ? 'b' : 'c'""", "b")]
    [InlineData("""/<\/.+>/.test('a') || /<\/s>/.test('</s>') ? 'b' : 'c'""", "b")]
    public void EvaluateJson_EscapedSlashAfterLessThan_KeepsTheMeaningOfTheOtherBackslashes(
        string code,
        string expected)
    {
        JsonNode? result = TestEvaluator.EvaluateJson(
            "{ \"a\": \"${{ " + code + " }}\" }",
            new ExpressionContext().WithString("text", "one\ntwo").WithNode("i", 1));

        Assert.Equal(expected, result!["a"]!.GetValue<string>());
    }

    // A statement can end at a line break without a semicolon.
    [Theory]
    [InlineData("const open = /</g\\n// don't count }}\\nreturn 'a<b'.replace(open, '&lt;')")]
    [InlineData("const open = /</g\n// don't count }}\nreturn 'a<b'.replace(open, '&lt;')")]
    [InlineData("const open = /</g // it's <\nconst quote = /\"/g\nreturn 'a<b'.replace(open, '&lt;')")]
    public void EvaluateJson_RegularExpressionOfLessThanAtTheEndOfALine_IsRead(string code)
    {
        JsonNode? result = TestEvaluator.EvaluateJson("[\"${{ " + code + " }}\"]", new ExpressionContext());

        Assert.Equal("a&lt;b", result![0]!.GetValue<string>());
    }

    [Theory]
    [InlineData("${{ 'a<b'.split(i > 1 && /</ || />/).length }}, ${{ 1 // }}\\n + 1 }}", "1, 2")]
    [InlineData("${{ const sign = i > 1 && /</g || />/g; /* it's }} */ return 'a>b'.replace(sign, '-') }}", "a-b")]
    public void EvaluateJson_RegularExpressionOfLessThanBeforeOr_IsRead(string value, string expected)
    {
        JsonNode? result = TestEvaluator.EvaluateJson(
            "[\"" + value + "\"]",
            new ExpressionContext().WithNode("i", 1));

        Assert.Equal(expected, result![0]!.GetValue<string>());
    }

    // As JSON, /\\/ is /\/, which goes on to the next slash.
    [Theory]
    [InlineData("""/\\/.test('a') ? 4 / 2 : 3""", "3")]
    [InlineData("""/\\/.test('a') ? 4 / 2 / 2 : 3""", "3")]
    [InlineData("""'a\\b'.split(/\\/).length / 2""", "1")]
    public void EvaluateJson_EscapedBackslashInRegularExpressionBeforeADivision_IsReadAsWritten(
        string code,
        string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateJson("[\"${{ " + code + " }}\"]", new ExpressionContext());

        Assert.Equal(expectedJson, result![0]!.ToJsonString());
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
    [InlineData("${{ `x // ${ 1 /* y */ + 1 } }} z` }}", "\"x // 2 }} z\"")]
    [InlineData("${{ 1 // one }}", "1")]
    [InlineData("${{ 1 /* }} */ + 1 }} and ${{ /}}/.test('}}') }}", "\"2 and true\"")]
    public void Evaluate_TextOrCommentWithQuotesAndBraces_EndsTheMarkerAsJavaScriptReadsIt(
        string value,
        string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value);

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    // Plain quotes make the text wrong as JSON, and the wrong code is still an error of JavaScript.
    [Theory]
    [InlineData("""order["\x"]""")]
    [InlineData("""["a", "\u12"]""")]
    [InlineData("""["a", 0x]""")]
    [InlineData("""["a", { b: 1_ }]""")]
    public void EvaluateJson_WrongEscapeOrNumberBesidePlainQuotes_GivesTheErrorOfJavaScript(string code)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateJson(
                "{ \"a\": \"${{ " + code + " }}\", \"b\": \"${{ \"c\" }}\" }",
                new ExpressionContext()));

        Assert.Equal("$.a", exception.Path);
        Assert.Equal(code, exception.Expression);
        Assert.IsType<JavaScriptException>(exception.InnerException);
    }

    [Fact]
    public void EvaluateJson_QuoteNotClosedBesidePlainQuotes_IsNotClosedByAnotherString()
    {
        const string json = """["${{ "x" + 'a }}", "it's ${{ 1 }}"]""";

        JsonException exception = Assert.ThrowsAny<JsonException>(
            () => TestEvaluator.EvaluateJson(json, new ExpressionContext()));

        Assert.StartsWith(
            "The 'JavaScript' language finds no '}}' that ends this marker.",
            exception.Message,
            StringComparison.Ordinal);
        Assert.Equal(2, exception.BytePositionInLine);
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
