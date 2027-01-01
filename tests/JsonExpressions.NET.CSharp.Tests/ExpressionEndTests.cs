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
    [InlineData("${{ 1 // one }}", "1")]
    [InlineData("${{ 1 /* }} */ + 1 }} and ${{ \"}}\".Length }}", "\"2 and 2\"")]
    public void Evaluate_TextOrCommentWithQuotesAndBraces_EndsTheMarkerAsCSharpReadsIt(
        string value,
        string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value);

        Assert.Equal(expectedJson, result?.ToJsonString() ?? "null");
    }

    // The text is not valid JSON either, but the error is about the C#.
    [Theory]
    [InlineData("""Regex.IsMatch("a1", "\d+")""", "CS1009")]
    [InlineData("""string.Concat($"{1:\d}", "a")""", "CS1009")]
    [InlineData("""string.Concat("a", 'abc')""", "CS1012")]
    [InlineData("""string.Concat("a", '')""", "CS1011")]
    [InlineData("""string.Concat("a", 99999999999999999999)""", "CS1021")]
    [InlineData("""string.Concat("a", 1e999)""", "CS0594")]
    [InlineData("""string.Concat("a", 0x)""", "CS1013")]
    public void EvaluateJson_TextOrNumberThatCSharpRefuses_GivesTheErrorOfCSharp(string code, string expectedError)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateJson("{ \"a\": \"${{ " + code + " }}\" }"));

        Assert.Equal(code, exception.Expression);
        Assert.StartsWith(expectedError, exception.InnerException?.Message, StringComparison.Ordinal);
    }

    // As JSON, '\\' is '\' and '\u0027' is ''', which are both wrong in C#. As it is written, '\/' is wrong.
    [Theory]
    [InlineData("""string.Concat('\\', '\u0027')""", "\\'")]
    [InlineData("""string.Concat('\u0027', '\u0027')""", "''")]
    [InlineData("""string.Concat('a', 'b').Split('\\')[0] /* don't */""", "ab")]
    [InlineData("""string.Concat('a', '\/').Split('\/')[0] + 4 / 2""", "a2")]
    public void EvaluateJson_CharacterThatIsRightInOneReading_IsReadThatWay(string code, string expected)
    {
        JsonNode? result = TestEvaluator.EvaluateJson("{ \"a\": \"${{ " + code + " }}\" }");

        Assert.Equal(expected, result!["a"]!.GetValue<string>());
    }

    // The marker then ends where its quotes and braces end, so that C# says what is wrong.
    [Fact]
    public void Evaluate_CommentNotEnded_GivesTheErrorOfCSharp()
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString("${{ 1\n  /* one }}"));

        Assert.Equal("C#", exception.Language);
        Assert.Equal("1\n  /* one", exception.Expression);
        Assert.StartsWith("CS1035 at 2:3: ", exception.InnerException?.Message, StringComparison.Ordinal);
    }
}
