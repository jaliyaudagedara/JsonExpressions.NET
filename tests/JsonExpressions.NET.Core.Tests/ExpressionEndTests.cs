using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

/// <summary>
/// The language finds the end of a marker. A language that does not say how gets a reader of quotes and braces.
/// </summary>
public sealed class ExpressionEndTests
{
    private const string NotClosed =
        "The value at '$' has invalid expression syntax. The '${{' marker at index 0 has no '}}' that ends it. Check its "
        + "code for a brace or quote that is not closed: a '}}' inside { }, in a text or in a comment does not count.";

    [Theory]
    [InlineData("${{ a // note }}", "<a // note>")]
    [InlineData("${{ /*/item }}", "</*/item>")]
    [InlineData("${{ a /* }} */", "<a /*> */")]
    [InlineData("${{ a \\'}}' }}", "<a \\'}}'>")]
    [InlineData("${{ 'a }} b' }} and ${{ {c:{d:1}} }}", "<'a }} b'> and <{c:{d:1}}>")]
    public void EvaluateString_LanguageWithoutItsOwnWay_CountsQuotesAndBraces(string value, string expected)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value, new FakeLanguage());

        Assert.Equal(expected, result!.GetValue<string>());
    }

    [Theory]
    [InlineData("${{ a // don't\n + b }}")]
    [InlineData("${{ a /* it's */ }}")]
    [InlineData("${{ /\\{/ }}")]
    public void EvaluateString_LanguageWithoutItsOwnWayAndQuoteOrBraceNotClosed_DoesNotCloseTheMarker(string value)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString(value, new FakeLanguage()));

        Assert.Equal(NotClosed, exception.Message);
    }

    [Fact]
    public void EvaluateString_MarkerNotClosedAfterText_GivesItsIndex()
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString("abc ${{ x", new FakeLanguage()));

        Assert.Equal(NotClosed.Replace("index 0", "index 4", StringComparison.Ordinal), exception.Message);
    }

    [Fact]
    public void EvaluateString_LanguageWithItsOwnWay_EndsEachMarkerWhereTheLanguageSays()
    {
        EndFindingLanguage language = new(code => code.IndexOf("#}}", StringComparison.Ordinal) + 1);

        JsonNode? result = Evaluate("${{ a }} b #}} and ${{ 'c #}}", language);

        Assert.Equal("<a }} b #> and <'c #>", result!.GetValue<string>());
    }

    [Fact]
    public void EvaluateString_LanguageFindsNoEnd_CountsQuotesAndBracesFromThatMarkerOn()
    {
        EndFindingLanguage language = new(code => code.StartsWith(" a", StringComparison.Ordinal) ? 3 : -1);

        JsonNode? result = Evaluate("${{ a }}, ${{ 'b }}' }} and ${{ c }}", language);

        Assert.Equal("<a>, <'b }}'> and <c>", result!.GetValue<string>());
        Assert.Equal(2, language.CodeLengths.Count);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-2)]
    [InlineData(int.MaxValue)]
    public void EvaluateString_LanguageGivesAnIndexThatIsNoEnd_ThrowsAndNamesTheLanguage(int index)
    {
        EndFindingLanguage language = new(_ => index);

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => Evaluate("${{ a }}", language));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal(
            $"The 'Lexing' language's FindExpressionEnd returned {index}, which is not the index of a '}}}}' in the "
            + "code.",
            exception.InnerException.Message);
    }

    [Fact]
    public void EvaluateNode_LanguageThrowsWhileItFindsTheEnd_ThrowsAsForAnExpressionThatFails()
    {
        FormatException cause = new("Not a number.");
        EndFindingLanguage language = new(_ => throw cause);
        JsonObject document = new()
        {
            ["a"] = "x ${{ b }}",
        };

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateNode(document, language));

        Assert.Equal(
            "The expression at '$.a' failed in the 'Lexing' language. See the inner exception for the cause.",
            exception.Message);
        Assert.Equal("$.a", exception.Path);
        Assert.Equal("x ${{ b }}", exception.Expression);
        Assert.Equal("Lexing", exception.Language);
        Assert.Same(cause, exception.InnerException);
    }

    [Fact]
    public void EvaluateString_LongExpression_GivesTheLanguageLongerCopiesUntilTheEndIsInOne()
    {
        EndFindingLanguage language = EndFindingLanguage.WithQuotesAndBraces();
        string expression = new('a', 2000);

        JsonNode? result = Evaluate("${{" + expression + "}}" + new string('x', 100_000), language);

        Assert.Equal([256, 1024, 4096], language.CodeLengths);
        Assert.StartsWith("<" + expression + ">x", result!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public void EvaluateString_ManyMarkersInOneValue_AsksTheLanguageOnceForEach()
    {
        EndFindingLanguage language = EndFindingLanguage.WithQuotesAndBraces();
        string value = string.Concat(Enumerable.Repeat("${{ a }} and ", 20_000));

        Evaluate(value, language);

        Assert.Equal(20_000, language.CodeLengths.Count);
        Assert.All(language.CodeLengths, length => Assert.InRange(length, 0, 256));
    }

    // The text that the language reads must not grow with the number of markers times the length of the value.
    [Fact]
    public void EvaluateString_ManyMarkersThatTheLanguageCannotEnd_AsksTheLanguageForTheFirstOnly()
    {
        EndFindingLanguage language = new(_ => -1);
        string value = string.Concat(Enumerable.Repeat("${{ a }} and ", 20_000));

        JsonNode? result = Evaluate(value, language);

        Assert.StartsWith("<a> and <a> and ", result!.GetValue<string>(), StringComparison.Ordinal);
        Assert.InRange(language.CodeLengths.Sum(length => (long)length), value.Length, 2L * value.Length);
    }

    private static JsonNode? Evaluate(string value, EndFindingLanguage language)
    {
        return TestEvaluator.EvaluateString(value, new JsonExpressionEvaluator(language));
    }
}
