using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

/// <summary>
/// Valid JSON with code that a person typed: EvaluateJson reads each marker of that string by itself, as JSON or as it is
/// written. The language of these tests cannot read a line feed or a tab.
/// </summary>
public sealed class StringsAsWrittenTests
{
    [Theory]
    [InlineData("""{ "a": "${{ f('\n') }}" }""", "f('\\n')")]
    [InlineData("""{ "a": "${{ f('\\') + '\t' }}" }""", "f('\\\\') + '\\t'")]
    [InlineData("""{ "a": "${{ f(\u0027\n\u0027) }}" }""", "f(\\u0027\\n\\u0027)")]
    public void EvaluateJson_CodeThatTheLanguageCannotReadAsJson_IsTakenAsWritten(string json, string expectedExpression)
    {
        EndFindingLanguage language = CreateLanguage();

        TestEvaluator.EvaluateJson(json, language);

        Assert.Equal([expectedExpression], language.Calls);
    }

    [Fact]
    public void EvaluateJson_CodeThatTheLanguageReadsAsJson_IsNotTakenAsWritten()
    {
        EndFindingLanguage language = CreateLanguage();

        TestEvaluator.EvaluateJson("""{ "a": "${{ f('\\') + \"\u0041\" }}" }""", language);

        Assert.Equal(["f('\\') + \"A\""], language.Calls);
    }

    // Most programs write every slash the same way, so code with a plain one and an escaped one was typed.
    [Theory]
    [InlineData("""[ "${{ /a\/b\\/ }}" ]""", "/a\\/b\\\\/")]
    [InlineData("""[ "${{ f('a\/b\\') }}" ]""", "f('a/b\\')")]
    [InlineData("""[ "${{ /a\\/b\\/ }}" ]""", "/a\\/b\\/")]
    [InlineData("""[ "/ \/ ${{ f('\\') }}" ]""", "f('\\')")]
    public void EvaluateJson_CodeWithSlashes_IsTakenAsWrittenWhenOnlySomeAreEscaped(
        string json,
        string expectedExpression)
    {
        EndFindingLanguage language = CreateLanguage();

        TestEvaluator.EvaluateJson(json, language);

        Assert.Equal([expectedExpression], language.Calls);
    }

    [Fact]
    public void EvaluateJson_SlashesInSeveralStrings_TakesEachStringByItself()
    {
        EndFindingLanguage language = CreateLanguage();

        TestEvaluator.EvaluateJson("""[ "${{ /a\/b/ }}", "/ ${{ f('\n') }}", "/ ${{ g('\\') }}" ]""", language);

        Assert.Equal(["/a\\/b/", "f('\\n')", "g('\\')"], language.Calls);
    }

    [Fact]
    public void EvaluateJson_StringTakenAsWritten_KeepsTheRulesOfJsonAroundItsMarkers()
    {
        EndFindingLanguage language = CreateLanguage();

        JsonNode? result = TestEvaluator.EvaluateJson(
            """
            {
                "a": "say \"hi\"\n${{ f('\n') }} \u0041 ${{ g('\\') }}\t"
            }
            """,
            language);

        Assert.Equal(["f('\\n')", "g('\\')"], language.Calls);
        Assert.Equal("say \"hi\"\n<f('\\n')> A <g('\\')>\t", result!["a"]!.GetValue<string>());
    }

    // The code of d is read as written, whatever the strings and names before it look like.
    [Fact]
    public void EvaluateJson_SeveralStringsAndNames_TakesAsWrittenOnlyTheMarkersThatTheLanguageCannotRead()
    {
        EndFindingLanguage language = CreateLanguage();

        JsonNode? result = TestEvaluator.EvaluateJson(
            """
            {
                "${{ f('\n') }}": "é \" ${{ a }}",
                "b": [
                    "\u0024{{ b('\\') }}",
                    {
                        "c": "plain \n text",
                        "${{ c }}": "${{ c('\n') }}",
                        "d": 1
                    },
                    "${{ d('\t') }} and ${{ e('\\') }}"
                ],
                "e": "${{ f('\\') }}"
            }
            """,
            language);

        Assert.Equal(["a", "b('\\')", "c('\\n')", "d('\\t')", "e('\\')", "f('\\')"], language.Calls);
        Assert.Equal("<c('\\n')>", result!["b"]![1]!["${{ c }}"]!.GetValue<string>());
    }

    // The second marker has no end, as written or as JSON, so the string is read as JSON, where the language reports
    // its own error.
    [Fact]
    public void EvaluateJson_StringWithAMarkerThatHasNoEndEitherWay_IsReadAsJsonByItsQuotesAndBraces()
    {
        EndFindingLanguage language = CreateLanguage();

        TestEvaluator.EvaluateJson("""{ "a": "${{ f('\n') }} and ${{ g('\n') \u007d\u007d" }""", language);

        Assert.Equal(["f('\n')", "g('\n')"], language.Calls);
    }

    // The language of this test takes the first }} that it sees, so it would find one in the next string.
    [Theory]
    [InlineData("""["${{ 1 +\n", "+ 2 }}"]""", "$[0]")]
    [InlineData("""{ "a": "${{ '\n", "b": "user", "c": "' }}" }""", "$.a")]
    [InlineData("""{ "a": { "b": "${{ 1 \n", "c": { "d": "x" }}}""", "$.a.b")]
    public void EvaluateJson_MarkerWithoutAnEndInItsString_ThrowsAlsoWhenALaterStringHasAnEnd(
        string json,
        string expectedPath)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateJson(json, CreateLanguage()));

        Assert.Equal(expectedPath, exception.Path);
        Assert.Equal(
            $"The value at '{expectedPath}' has invalid expression syntax. The '${{{{' marker at index 0 has no "
            + "'}}' that ends it. Check its code for a brace or quote that is not closed: a '}}' inside { }, in a text "
            + "or in a comment does not count.",
            exception.Message);
    }

    [Fact]
    public void EvaluateNodeAndEvaluateString_CodeThatTheLanguageCannotRead_IsReadByItsQuotesAndBraces()
    {
        EndFindingLanguage language = CreateLanguage();
        JsonObject document = new()
        {
            ["a"] = "${{ f('\n') }}",
        };

        TestEvaluator.EvaluateNode(document, language);
        TestEvaluator.EvaluateString("${{ g('\t') }}", language);

        Assert.Equal(["f('\n')", "g('\t')"], language.Calls);
    }

    // As JSON, as written, and as JSON once more before its quotes and braces are counted.
    [Fact]
    public void EvaluateJson_ManyStringsThatTheLanguageCannotReadEitherWay_GivesTheLanguageEachStringThreeTimes()
    {
        EndFindingLanguage language = new(_ => -1);
        string json = "[" + string.Join(',', Enumerable.Repeat("\"${{ a }}\"", 20_000)) + "]";

        JsonNode? result = TestEvaluator.EvaluateJson(json, language);

        Assert.Equal("<a>", result![19_999]!.GetValue<string>());
        Assert.Equal(60_000, language.CodeLengths.Count);
        Assert.All(language.CodeLengths, length => Assert.InRange(length, 0, 8));
    }

    // Finds the first }} as JavaScript and C# do for code without braces, and no end after a line feed or a tab.
    private static EndFindingLanguage CreateLanguage()
    {
        return new EndFindingLanguage(code =>
        {
            int end = code.IndexOf("}}", StringComparison.Ordinal);

            return end < 0 || code.AsSpan(0, end).ContainsAny('\n', '\t') ? -1 : end;
        });
    }
}
