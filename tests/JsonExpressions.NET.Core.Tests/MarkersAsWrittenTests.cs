using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

/// <summary>
/// Text that is not valid JSON because of the code in its markers: EvaluateJson reads each marker by itself, as JSON or
/// as it is written. In the rows of the theories, <c>&lt;br&gt;</c> stands for a line feed in the text.
/// </summary>
public sealed class MarkersAsWrittenTests
{
    private const string NoEnd =
        "The 'Fake' language finds no '}}' that ends this marker. Check its code for a brace or quote that is not "
        + "closed. The text is not valid JSON, so its code is read as it is written: see the inner exception.";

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

    [Theory]
    [InlineData("""${{ f(/\\d/, '') }}""", "f(/\\d/, '')")]
    [InlineData("""${{ f(/\\d\\/a/, '\u00e9') }}""", "f(/\\d\\/a/, 'é')")]
    [InlineData("""${{ \u0027\\d\u0027 }}""", "'\\d'")]
    [InlineData("""${{ \"a\" + \r\n\t\b\f\"}}\" \u007d\u007d""", "\"a\" + \r\n\t\b\f\"}}\"")]
    [InlineData("""${{ f('a\/b\\d') }}""", "f('a/b\\d')")]
    [InlineData("""${{ \"<\/b>/\" }}""", "\"</b>/\"")]
    public void EvaluateJson_MarkerSavedAsJsonBesideOneWithAPlainQuote_IsReadAsJson(
        string savedMarker,
        string expectedExpression)
    {
        string json = "{ \"a\": \"" + savedMarker + " and ${{ \"b\" }}\", \"c\": \"" + savedMarker + "\" }";

        Assert.Equal(
            [expectedExpression, "\"b\"", expectedExpression],
            EvaluateAndGetExpressions(json));
    }

    // The last one has half of a surrogate pair, which the value of a JSON string can't have.
    [Theory]
    [InlineData("""'\\' + '}}'""")]
    [InlineData("""/\d\\/""")]
    [InlineData("""/a\/b\\/""")]
    [InlineData("""/[\ud800-\udbff]\\/""")]
    public void EvaluateJson_MarkerTypedBesideOneWithAPlainQuote_IsReadAsItIsWritten(string code)
    {
        string json = "[\"${{ " + code + " }}\", \"${{ \"b\" }}\"]";

        Assert.Equal([code, "\"b\""], EvaluateAndGetExpressions(json));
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

    [Fact]
    public void EvaluateJson_ListItemAfterAnObject_IsReadForMarkers()
    {
        string json =
            """
            [
                {
                    "a": 1
                },
                "${{ "b" }}"
            ]
            """;

        Assert.Equal(["\"b\""], EvaluateAndGetExpressions(json));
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
        "[1 2]",
        4,
        9)]
    [InlineData(
        """{<br>  "a": "${{<br>x é }}" 1<br>}""",
        "[\"x\" 1]",
        2,
        9)]
    [InlineData(
        """{<br>  "a": "${{ "é\n" +<br>'"' }} é" 1<br>}""",
        "[\"x\" 1]",
        2,
        11)]
    [InlineData(
        """{<br>  "a": "${{ "é" }}", "b": "${{ "\\" }}",<br>  "c": 1 2<br>}""",
        "[1 2]",
        2,
        9)]
    [InlineData(
        """{<br>  "a": "${{ \"é\" }} ${{ "é" }} ${{ \u0027x\u0027 }}" 1<br>}""",
        "[\"x\" 1]",
        1,
        56)]
    [InlineData(
        """{<br>  "a": "${{<br>x<br>}} and<br>more"<br>}""",
        "[\"\n\"]",
        3,
        6)]
    [InlineData(
        "{\r\n  \"a\": \"${{\r\nx\r\n}}\",\r\n  \"b\": 1 2\r\n}",
        "[1 2]",
        4,
        9)]
    [InlineData(
        """{<br>  "a": "${{ "x" }} \q"<br>}""",
        "[\"\\q\"]",
        1,
        20)]
    public void EvaluateJson_TextBrokenAfterMarkerAsWritten_ThrowsWithThePositionInTheCallersText(
        string json,
        string sameMistake,
        long expectedLineNumber,
        long expectedBytePositionInLine)
    {
        string parserMessage = Assert.ThrowsAny<JsonException>(() => JsonNode.Parse(sameMistake)).Message;
        string sentence = parserMessage[..parserMessage.IndexOf(" LineNumber: ", StringComparison.Ordinal)];

        JsonException exception = EvaluateExpectingJsonException(TestEvaluator.WithLineBreaks(json));

        Assert.Equal(expectedLineNumber, exception.LineNumber);
        Assert.Equal(expectedBytePositionInLine, exception.BytePositionInLine);
        Assert.Equal(
            $"{sentence} LineNumber: {expectedLineNumber} | BytePositionInLine: {expectedBytePositionInLine}.",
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
            $"{NoEnd} LineNumber: {expectedLineNumber} | BytePositionInLine: {expectedBytePositionInLine}.",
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
                " Write a quote as \", not as \\\".",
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

    // Twice to write the code as JSON, once for each way to read it, and once when the string is evaluated.
    [Fact]
    public void EvaluateJson_ManyMarkersSavedAsJsonBesideOneWithAPlainQuote_GivesTheLanguageShortCopies()
    {
        EndFindingLanguage language = EndFindingLanguage.WithQuotesAndBraces();
        string json = "[" + string.Concat(Enumerable.Repeat("\"${{ f('a\\\\b') }}\",", 10_000)) + "\"${{ \"c\" }}\"]";

        TestEvaluator.EvaluateJson(json, language);

        Assert.Equal(30_002, language.CodeLengths.Count);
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
