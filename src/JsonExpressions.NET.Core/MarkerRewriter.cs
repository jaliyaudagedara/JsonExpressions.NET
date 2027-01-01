using System.Text.Json;

namespace JsonExpressions.NET;

/// <summary>
/// Makes valid JSON of text in which the code of a marker can be as its author typed it, with its quotes, backslashes
/// and line breaks. Each marker is read by itself. Everything else keeps the rules of JSON.
/// </summary>
internal sealed class MarkerRewriter
{
    private readonly string _json;

    private readonly IExpressionLanguage _language;

    private readonly JsonRewrite _jsonRewrite;

    private readonly bool _countsQuotesAfterMiss;

    // The first marker for which the language found no end, or -1.
    private int _missedMarkerStart = -1;

    private MarkerRewriter(
        string json,
        IExpressionLanguage language,
        JsonRewrite jsonRewrite,
        bool countsQuotesAfterMiss)
    {
        _json = json;
        _language = language;
        _jsonRewrite = jsonRewrite;
        _countsQuotesAfterMiss = countsQuotesAfterMiss;
    }

    /// <summary>
    /// Writes the code of every marker in a string value as JSON, unless it is JSON already. The language is not asked
    /// again after the first marker for which it finds no end, so text without any end is read once.
    /// </summary>
    /// <param name="json">The text.</param>
    /// <param name="language">The language, which finds the end of each marker.</param>
    /// <param name="jsonRewrite">Gets the code as JSON.</param>
    /// <param name="countsQuotesAfterMiss">
    /// Whether quotes and braces are counted when the language finds no end, so that the language itself reports code
    /// that it cannot read.
    /// </param>
    /// <returns>
    /// -1 if every marker has an end, otherwise the index of the first one for which the language finds none.
    /// </returns>
    public static int Rewrite(
        string json,
        IExpressionLanguage language,
        JsonRewrite jsonRewrite,
        bool countsQuotesAfterMiss)
    {
        return new MarkerRewriter(json, language, jsonRewrite, countsQuotesAfterMiss).ReadDocument();
    }

    private int ReadDocument()
    {
        // One bit for each open object or array, set for an object. 64 bits are enough: JsonLimits.MaxDepth is 64.
        ulong objects = 0;
        bool isNameNext = false;
        int index = 0;

        while (index < _json.Length)
        {
            char character = _json[index++];

            switch (character)
            {
                case '{':
                    objects = (objects << 1) | 1;
                    isNameNext = true;
                    break;
                case '[':
                    objects <<= 1;
                    isNameNext = false;
                    break;
                case '}' or ']':
                    objects >>= 1;
                    break;
                case ',':
                    isNameNext = (objects & 1) == 1;
                    break;
                case '"':
                    index = ReadString(index, hasMarkers: !isNameNext);

                    if (index < 0)
                    {
                        return _missedMarkerStart;
                    }

                    isNameNext = false;
                    break;
            }
        }

        return -1;
    }

    // Returns the index after the closing quote, or -1 when a marker has no end.
    private int ReadString(int index, bool hasMarkers)
    {
        while (index < _json.Length)
        {
            char character = _json[index];

            if (character == '"')
            {
                return index + 1;
            }

            if (character == '\\')
            {
                index += 2;
            }
            else if (hasMarkers && IsMarkerStart(index))
            {
                index = ReadMarker(index);

                if (index < 0)
                {
                    return -1;
                }
            }
            else
            {
                index++;
            }
        }

        return index;
    }

    // Returns the index after the marker, or -1 when it has no end.
    private int ReadMarker(int markerStart)
    {
        int codeStart = markerStart + StringValueParser.MarkerStart.Length;

        if (_missedMarkerStart < 0)
        {
            int markerEnd = ReadAsLanguage(codeStart);

            if (markerEnd >= 0)
            {
                return markerEnd;
            }

            _missedMarkerStart = markerStart;
        }

        return _countsQuotesAfterMiss ? ReadByQuotes(codeStart) : -1;
    }

    // The first }} is the end, unless it is inside quotes or braces: a quote that is not closed could otherwise end in
    // another string value.
    private int ReadByQuotes(int codeStart)
    {
        int codeLength = _json.AsSpan(codeStart).IndexOf(StringValueParser.MarkerEnd);

        if (codeLength < 0)
        {
            return -1;
        }

        int markerEnd = codeStart + codeLength + StringValueParser.MarkerEnd.Length;

        if (MarkerEndFinder.FindDefault(_json.AsSpan(codeStart..markerEnd)) < 0)
        {
            return -1;
        }

        WriteAsJson(codeStart, codeLength);

        return markerEnd;
    }

    // Returns the index after the marker, or -1 when its code has no end, neither as written nor as JSON.
    private int ReadAsLanguage(int codeStart)
    {
        foreach (string text in MarkerEndFinder.GetCopies(_json, codeStart))
        {
            int codeLength = MarkerEndFinder.FindInCopy(_language, text);
            int markerEnd = codeLength < 0 ? -1 : codeLength + StringValueParser.MarkerEnd.Length;
            int jsonMarkerEnd = FindEndAsJson(markerEnd < 0 ? text : text[..markerEnd], markerEnd);

            if (jsonMarkerEnd >= 0)
            {
                return codeStart + jsonMarkerEnd;
            }

            if (markerEnd >= 0)
            {
                WriteAsJson(codeStart, codeLength);

                return codeStart + markerEnd;
            }
        }

        return -1;
    }

    // Returns the index after the marker, or -1 when its code is not JSON. Code that has an end as written is JSON only
    // if it ends at the same place, and if nobody typed its slashes.
    private int FindEndAsJson(string text, int markerEndAsWritten)
    {
        // Without a backslash, the code is the same either way.
        if (!text.Contains('\\', StringComparison.Ordinal)
            || (markerEndAsWritten >= 0 && JsonStringContent.HasTypedSlashes(text)))
        {
            return -1;
        }

        JsonStringContent jsonStringContent = JsonStringContent.Read(text);
        int codeLength = MarkerEndFinder.FindInCopy(_language, jsonStringContent.Characters);

        if (codeLength < 0)
        {
            return -1;
        }

        int markerEnd = jsonStringContent.ToTextIndex(codeLength + StringValueParser.MarkerEnd.Length);

        return markerEndAsWritten < 0 || markerEnd == markerEndAsWritten ? markerEnd : -1;
    }

    private bool IsMarkerStart(int index)
    {
        return _json.AsSpan(index).StartsWith(StringValueParser.MarkerStart, StringComparison.Ordinal);
    }

    private void WriteAsJson(int codeStart, int codeLength)
    {
        ReadOnlySpan<char> code = _json.AsSpan(codeStart, codeLength);
        string encoded = JsonEncodedText.Encode(code).Value;

        if (!code.SequenceEqual(encoded))
        {
            _jsonRewrite.Replace(codeStart, codeLength, encoded);
        }
    }
}
