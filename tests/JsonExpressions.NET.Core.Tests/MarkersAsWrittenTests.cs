using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

/// <summary>
/// Text that is not valid JSON because of the code in its markers: EvaluateJson takes that code as it is written. In
/// the rows of the theories, <c>&lt;br&gt;</c> stands for a line feed in the text.
/// </summary>
public sealed class MarkersAsWrittenTests
{
    private const string NoEnd =
        " So the code in its markers is read as it is written, and the 'Fake' language finds no '}}' that ends this "
        + "marker, or cannot read its code.";

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    [InlineData("\t")]
    public void EvaluateJson_LineBreakOrTabInMarker_GivesTheLanguageTheCharactersTyped(string typed)
    {
        string json = "{ \"a\": \"${{ first" + typed + "second }}\" }";

        Assert.Equal(["first" + typed + "second"], EvaluateAndGetExpressions(json));
    }

    [Fact]
    public void EvaluateJson_MarkerOnSeveralLines_KeepsTheLinesAndTheQuotesOfTheExpression()
    {
        string json =
            """
            {
                "skus": "${{
                    order.items
                        .Select(item => new
                        {
                            item.sku
                        })
                }}",
                "phone": "${{ customer.phone ?? "none" }}"
            }
            """;
        string firstExpression = string.Join(
            '\n',
            "order.items",
            "            .Select(item => new",
            "            {",
            "                item.sku",
            "            })");

        Assert.Equal([firstExpression, "customer.phone ?? \"none\""], EvaluateAndGetExpressions(json));
    }

    [Theory]
    [InlineData("""${{ "a" }}""", "\"a\"")]
    [InlineData("""${{ "}}" + '}}' + `}}` }}""", "\"}}\" + '}}' + `}}`")]
    [InlineData(
        """${{ "a\nb" + "\\" + '\d' + "\"" + "\u0041" }}""",
        "\"a\\nb\" + \"\\\\\" + '\\d' + \"\\\"\" + \"\\u0041\"")]
    [InlineData("""${{ "a" +<br>	'\t' }}""", "\"a\" +\n\t'\\t'")]
    [InlineData("""${{ ({a: {b: "é"}}).a<br> .b }}""", "({a: {b: \"é\"}}).a\n .b")]
    [InlineData("""$${{ "a" }}""", "\"a\"")]
    [InlineData("""${${{ "a" }}""", "\"a\"")]
    public void EvaluateJson_TextThatIsNotJson_GivesTheLanguageTheCodeAsItIsWritten(
        string jsonStringContent,
        string expectedExpression)
    {
        string json = TestEvaluator.WithLineBreaks("[\"" + jsonStringContent + "\"]");

        Assert.Equal([expectedExpression], EvaluateAndGetExpressions(json));
    }

    [Fact]
    public void EvaluateJson_TextAroundMarkersAsWritten_KeepsTheRulesOfJson()
    {
        string json =
            """
            {
                "a": "say \"hi\" \u0041\n${{ "one" }}, ${{ two
                    + "2" }} and \\${{ '\\' }}!"
            }
            """;
        FakeLanguage language = new();

        JsonNode? result = TestEvaluator.EvaluateJson(json, language);

        Assert.Equal(["\"one\"", "two\n        + \"2\"", "'\\\\'"], language.Calls);
        Assert.Equal(
            "say \"hi\" A\n<\"one\">, <two\n        + \"2\"> and \\<'\\\\'>!",
            result!["a"]!.GetValue<string>());
    }

    // One plain quote makes the text no JSON, and then the code of every marker is as written.
    [Fact]
    public void EvaluateJson_OneMarkerWithAPlainQuote_TakesTheCodeOfEveryMarkerAsWritten()
    {
        string json =
            """
            {
                "a": "${{ \"x\" + '\\d' }}",
                "b": "${{ "y" }}"
            }
            """;
        EndFindingLanguage language = EndFindingLanguage.WithFirstEnd();

        TestEvaluator.EvaluateJson(json, language);

        Assert.Equal(["\\\"x\\\" + '\\\\d'", "\"y\""], language.Calls);
    }

    [Fact]
    public void EvaluateJson_ValidJson_GivesTheLanguageTheCodeThatTheJsonStandsFor()
    {
        string json =
            """
            {
                "a": "${{ \"x\" + '\\d' + \u0027\n\u0027 }}",
                "b": "\u0024{{ 1 }}"
            }
            """;
        EndFindingLanguage language = EndFindingLanguage.WithFirstEnd();

        TestEvaluator.EvaluateJson(json, language);

        Assert.Equal(["\"x\" + '\\d' + '\n'", "1"], language.Calls);
    }

    [Fact]
    public void EvaluateJson_RootStringOnSeveralLines_IsEvaluated()
    {
        string json =
            """
            "${{
                x
            }}"
            """;

        Assert.Equal(["x"], EvaluateAndGetExpressions(json));
    }

    [Fact]
    public void EvaluateJson_PropertyNames_AreNotReadForMarkers()
    {
        string json =
            """
            {
                "${{ a }}": "${{
                    one
                }}",
                "n\\": "${{
                    two
                }}",
                "${{ \"": "${{
                    three
                }}"
            }
            """;
        FakeLanguage language = new();

        JsonNode? result = TestEvaluator.EvaluateJson(json, language);

        Assert.Equal(["one", "two", "three"], language.Calls);
        Assert.Equal(["${{ a }}", "n\\", "${{ \""], result!.AsObject().Select(property => property.Key));
    }

    [Theory]
    [InlineData("""{<br>  "a": "x<br>y"<br>}""")]
    [InlineData("""{<br>  "a": "${{ x }} and<br>"<br>}""")]
    [InlineData("""{<br>  "a": "$${{ x }}<br>"<br>}""")]
    [InlineData("""{<br>  "a": "\u0024{{ x<br> }}"<br>}""")]
    [InlineData("""{<br>  "${{ a<br> }}": 1<br>}""")]
    [InlineData("""{<br>  "a": "${{ x }}",<br>  "b": tru<br>}""")]
    [InlineData("""{<br>  "a": "${{ x }}",<br>}""")]
    public void EvaluateJson_TextBrokenOutsideTheCodeOfMarkers_ThrowsWhatSystemTextJsonThrows(string json)
    {
        json = TestEvaluator.WithLineBreaks(json);
        JsonException expected = Assert.ThrowsAny<JsonException>(() => JsonNode.Parse(json));

        JsonException exception = EvaluateExpectingJsonException(json);

        Assert.IsType(expected.GetType(), exception);
        Assert.Equal(expected.Message, exception.Message);
        Assert.Equal(expected.LineNumber, exception.LineNumber);
        Assert.Equal(expected.BytePositionInLine, exception.BytePositionInLine);
    }

    [Theory]
    [InlineData(
        """{<br>  "a": "${{<br>x<br>}}",<br>  "b": 1 2<br>}""",
        "'2' is invalid after a value. Expected either ',', '}', or ']'.",
        4,
        9)]
    [InlineData(
        """{<br>  "a": "${{<br>x é }}" 1<br>}""",
        "'1' is invalid after a value. Expected either ',', '}', or ']'.",
        2,
        9)]
    [InlineData(
        """{<br>  "a": "${{ "é\n" +<br>'"' }} é" 1<br>}""",
        "'1' is invalid after a value. Expected either ',', '}', or ']'.",
        2,
        11)]
    [InlineData(
        """{<br>  "a": "${{ "é" }}", "b": "${{ "\\" }}",<br>  "c": 1 2<br>}""",
        "'2' is invalid after a value. Expected either ',', '}', or ']'.",
        2,
        9)]
    [InlineData(
        """{<br>  "a": "${{<br>x<br>}} and<br>more"<br>}""",
        "'0x0A' is invalid within a JSON string. The string should be correctly escaped.",
        3,
        6)]
    [InlineData(
        "{\r\n  \"a\": \"${{\r\nx\r\n}}\",\r\n  \"b\": 1 2\r\n}",
        "'2' is invalid after a value. Expected either ',', '}', or ']'.",
        4,
        9)]
    [InlineData(
        """{<br>  "a": "${{ "x" }} \q"<br>}""",
        "'q' is an invalid escapable character within a JSON string. The string should be correctly escaped.",
        1,
        20)]
    public void EvaluateJson_TextBrokenAfterMarkerAsWritten_ThrowsWithThePositionInTheCallersText(
        string json,
        string expectedMessage,
        long expectedLineNumber,
        long expectedBytePositionInLine)
    {
        JsonException exception = EvaluateExpectingJsonException(TestEvaluator.WithLineBreaks(json));

        Assert.Equal(expectedLineNumber, exception.LineNumber);
        Assert.Equal(expectedBytePositionInLine, exception.BytePositionInLine);
        Assert.Equal(
            $"{expectedMessage} LineNumber: {expectedLineNumber} | BytePositionInLine: {expectedBytePositionInLine}.",
            exception.Message);
        Assert.Null(exception.Path);
    }

    [Theory]
    [InlineData("""{<br>  "é": "é ${{<br>x""", 1, 12)]
    [InlineData("""{<br>  "a": "${{<br>x<br>"b": 1<br>}""", 1, 8)]
    [InlineData("""["${{ a", "<br>"]""", 0, 2)]
    [InlineData("""{<br>  "a": "${{ "x" }}",<br>  "b": "é ${{ "y }}"<br>}""", 2, 11)]
    public void EvaluateJson_MarkerAsWrittenWithoutAnEnd_ThrowsWithThePositionOfTheMarker(
        string json,
        long expectedLineNumber,
        long expectedBytePositionInLine)
    {
        json = TestEvaluator.WithLineBreaks(json);
        JsonException notJson = Assert.ThrowsAny<JsonException>(() => JsonNode.Parse(json));

        JsonException exception = EvaluateExpectingJsonException(json);

        Assert.Equal(
            $"The text cannot be read as JSON: {notJson.Message}{NoEnd} LineNumber: {expectedLineNumber} | BytePositionInLine: {expectedBytePositionInLine}.",
            exception.Message);
        Assert.Equal(expectedLineNumber, exception.LineNumber);
        Assert.Equal(expectedBytePositionInLine, exception.BytePositionInLine);
        Assert.Null(exception.Path);
        Assert.Equal(notJson.Message, Assert.IsAssignableFrom<JsonException>(exception.InnerException).Message);
    }

    [Theory]
    [InlineData("""["${{ \"x }}", 1,]""", true)]
    [InlineData("""["${{ 'x }}", "say \"hi\"",]""", false)]
    [InlineData("""["${{ "say \"hi\" }}"]""", false)]
    [InlineData("""["${{ 1 + ", "say \"hi\"" x]""", false)]
    public void EvaluateJson_MarkerAsWrittenWithoutAnEnd_SaysHowToWriteAQuoteWhenItsCodeHasOneOfJson(
        string json,
        bool hasQuoteOfJson)
    {
        JsonException exception = EvaluateExpectingJsonException(json);

        Assert.Equal(
            hasQuoteOfJson,
            exception.Message.Contains(
                " In that code, write a quote as \", not as \\\". LineNumber: 0 | BytePositionInLine: 2.",
                StringComparison.Ordinal));
    }

    [Fact]
    public void EvaluateJson_DuplicatePropertyNamesAfterMarkerOnSeveralLines_ThrowsJsonException()
    {
        string json =
            """
            {
                "a": "${{
                    x
                }}",
                "a": 1
            }
            """;

        JsonException exception = EvaluateExpectingJsonException(json);

        Assert.Null(exception.LineNumber);
    }

    [Fact]
    public void EvaluateJson_ValidJson_AsksTheLanguageForEachEndOnce()
    {
        EndFindingLanguage language = EndFindingLanguage.WithQuotesAndBraces();
        string json = "[" + string.Join(',', Enumerable.Repeat("\"${{ a }} and ${{ 'b' }}\"", 10_000)) + "]";

        TestEvaluator.EvaluateJson(json, language);

        Assert.Equal(20_000, language.CodeLengths.Count);
        Assert.All(language.CodeLengths, length => Assert.InRange(length, 0, 256));
    }

    // Once to write the code as JSON, and once when the string is evaluated.
    [Fact]
    public void EvaluateJson_ManyMarkersAsWritten_AsksTheLanguageForEachEndTwiceWithAShortCopy()
    {
        EndFindingLanguage language = EndFindingLanguage.WithQuotesAndBraces();
        string json = "[" + string.Join(',', Enumerable.Repeat("\"${{ \"a\" }} and ${{ 'b' }}\"", 10_000)) + "]";

        JsonNode? result = TestEvaluator.EvaluateJson(json, language);

        Assert.Equal("<\"a\"> and <'b'>", result![9_999]!.GetValue<string>());
        Assert.Equal(40_000, language.CodeLengths.Count);
        Assert.All(language.CodeLengths, length => Assert.InRange(length, 0, 256));
    }

    // The first marker without an end is an error at once: the language does not read the rest for each marker.
    [Theory]
    [InlineData("[", "\"${{ a \",")]
    [InlineData("[", "\"${{ \"a\",")]
    [InlineData("[", "\"${{ /* \",")]
    [InlineData("[\"", "${{ a ")]
    public void EvaluateJson_ManyMarkersAsWrittenWithoutAnEnd_GivesTheLanguageTheTextOnce(string start, string repeated)
    {
        EndFindingLanguage language = EndFindingLanguage.WithQuotesAndBraces();
        string json = start + string.Concat(Enumerable.Repeat(repeated, 20_000)) + "\n";

        JsonException exception = Assert.ThrowsAny<JsonException>(() => TestEvaluator.EvaluateJson(json, language));

        Assert.StartsWith("The text cannot be read as JSON: ", exception.Message, StringComparison.Ordinal);
        Assert.Contains(" finds no '}}' that ends this marker", exception.Message, StringComparison.Ordinal);
        Assert.InRange(language.CodeLengths.Sum(length => (long)length), 0, 2L * json.Length);
    }

    private static List<string> EvaluateAndGetExpressions(string json)
    {
        FakeLanguage language = new();
        TestEvaluator.EvaluateJson(json, language);

        return language.Calls;
    }

    private static JsonException EvaluateExpectingJsonException(string json)
    {
        return Assert.ThrowsAny<JsonException>(() => TestEvaluator.EvaluateJson(json, new FakeLanguage()));
    }
}
