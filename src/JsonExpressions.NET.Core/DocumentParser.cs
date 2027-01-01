using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Reads the JSON text of a document, also when only the code in its markers is not valid JSON.
/// </summary>
internal static class DocumentParser
{
    /// <returns>
    /// The document, with its strings as written, or with <see langword="null"/> for them when the text is not valid
    /// JSON.
    /// </returns>
    /// <exception cref="JsonException">The text around the code of the markers is not valid JSON.</exception>
    public static (JsonNode? Document, StringsAsWritten? StringsAsWritten) Parse(
        string json,
        IExpressionLanguage language)
    {
        try
        {
            return (JsonText.Parse(json), new StringsAsWritten(json));
        }
        catch (JsonException exception) when (exception.LineNumber is not null)
        {
            JsonRewrite jsonRewrite = new(json);
            int openMarkerStart = MarkerRewriter.Rewrite(json, language, jsonRewrite, countsQuotesAfterMiss: true);

            if (openMarkerStart >= 0)
            {
                throw jsonRewrite.CreateException(
                    DescribeMarkerWithoutEnd(json.AsSpan(openMarkerStart), language),
                    openMarkerStart,
                    exception);
            }

            return (Parse(jsonRewrite), StringsAsWritten: null);
        }
    }

    private static JsonNode? Parse(JsonRewrite jsonRewrite)
    {
        try
        {
            return JsonText.Parse(jsonRewrite.GetText());
        }
        catch (JsonException exception) when (jsonRewrite.MoveToCallerText(exception) is JsonException moved)
        {
            throw moved;
        }
    }

    private static string DescribeMarkerWithoutEnd(ReadOnlySpan<char> textFromMarker, IExpressionLanguage language)
    {
        int end = textFromMarker.IndexOf(StringValueParser.MarkerEnd, StringComparison.Ordinal);
        ReadOnlySpan<char> code = end < 0 ? [] : textFromMarker[..end];
        int firstQuote = code.IndexOf('"');
        string hint = firstQuote > 0 && code[firstQuote - 1] == '\\'
            ? " Write a quote as \", not as \\\"."
            : string.Empty;

        return $"The '{language.Name}' language finds no '{StringValueParser.MarkerEnd}' that ends this marker. Check its "
            + $"code for a brace or quote that is not closed.{hint} The text is not valid JSON, so its code is read as "
            + "it is written: see the inner exception.";
    }
}
