using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Splits the string values of one document, and decides for each whether the code in it is JSON or as it was typed.
/// </summary>
internal sealed class StringValueReader
{
    private readonly IExpressionLanguage _language;

    // Only there when the caller gave the document as valid JSON text.
    private readonly StringsAsWritten? _stringsAsWritten;

    private int _stringCount;

    public StringValueReader(IExpressionLanguage language, StringsAsWritten? stringsAsWritten)
    {
        _language = language;
        _stringsAsWritten = stringsAsWritten;
    }

    /// <summary>
    /// Splits a string value. Call it for every one, in the order of the document, because it counts them.
    /// </summary>
    /// <returns><see langword="null"/> when the value has no marker.</returns>
    /// <exception cref="InvalidMarkerException">A marker is not closed, or its expression is empty.</exception>
    public IReadOnlyList<StringValueSegment>? Read(string value)
    {
        int stringIndex = _stringCount++;

        if (!JsonExpressionEvaluator.ContainsExpression(value))
        {
            return null;
        }

        IReadOnlyList<StringValueSegment>? segments = _stringsAsWritten is null
            ? null
            : ReadJsonString(_stringsAsWritten, value, stringIndex);

        return segments ?? StringValueParser.Parse(value, _language);
    }

    private IReadOnlyList<StringValueSegment>? ReadJsonString(
        StringsAsWritten stringsAsWritten,
        string value,
        int stringIndex)
    {
        IReadOnlyList<StringValueSegment>? segments = stringsAsWritten.HasTypedSlashes(stringIndex, value)
            ? null
            : StringValueParser.ParseAsLanguageReads(value, _language);

        return segments ?? ReadAsWritten(stringsAsWritten, stringIndex);
    }

    // JSON has read the backslashes of the code, for example \n as a line break, and that is not the code that was
    // typed. So each marker is read by itself, as JSON or as it is written, if every marker then has an end.
    private IReadOnlyList<StringValueSegment>? ReadAsWritten(StringsAsWritten stringsAsWritten, int stringIndex)
    {
        string json = $"\"{stringsAsWritten.Read(stringIndex)}\"";
        JsonRewrite jsonRewrite = new(json);

        if (MarkerRewriter.Rewrite(json, _language, jsonRewrite, countsQuotesAfterMiss: false) >= 0)
        {
            return null;
        }

        // The string again, with the code written as JSON.
        string value = JsonNode.Parse(jsonRewrite.GetText())!.GetValue<string>();

        return StringValueParser.ParseAsLanguageReads(value, _language);
    }
}
