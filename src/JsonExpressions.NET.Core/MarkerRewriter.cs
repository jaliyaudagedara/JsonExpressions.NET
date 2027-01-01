using System.Text.Json;

namespace JsonExpressions.NET;

/// <summary>
/// Reads text in which the code of a marker can be JSON, or as its author typed it, with its quotes, backslashes and
/// line breaks. Each marker is read by itself. Everything else keeps the rules of JSON.
/// </summary>
internal sealed class MarkerRewriter
{
    private readonly string _json;

    private readonly IExpressionLanguage _language;

    private readonly JsonRewrite _jsonRewrite;

    private MarkerRewriter(string json, IExpressionLanguage language, JsonRewrite jsonRewrite)
    {
        _json = json;
        _language = language;
        _jsonRewrite = jsonRewrite;
    }

    /// <summary>
    /// Writes the code of every marker in a string value as JSON, unless it is JSON already. It stops at the first
    /// marker without an end, so text without any end is read once.
    /// </summary>
    /// <param name="json">The text.</param>
    /// <param name="language">The language, which finds the end of each marker.</param>
    /// <param name="jsonRewrite">Gets the code as JSON.</param>
    /// <returns>The index of the marker for which the language finds no end, or -1.</returns>
    public static int Rewrite(string json, IExpressionLanguage language, JsonRewrite jsonRewrite)
    {
        return new MarkerRewriter(json, language, jsonRewrite).ReadDocument();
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
                    index = ReadString(index, hasMarkers: !isNameNext, out int openMarkerStart);

                    if (openMarkerStart >= 0)
                    {
                        return openMarkerStart;
                    }

                    isNameNext = false;
                    break;
            }
        }

        return -1;
    }

    // Returns the index after the closing quote.
    private int ReadString(int index, bool hasMarkers, out int openMarkerStart)
    {
        while (index < _json.Length)
        {
            char character = _json[index];

            if (character == '"')
            {
                index++;
                break;
            }

            if (character == '\\')
            {
                index += 2;
            }
            else if (hasMarkers && IsMarkerStart(index))
            {
                int markerEnd = ReadMarker(index + StringValueParser.MarkerStart.Length);

                if (markerEnd < 0)
                {
                    openMarkerStart = index;

                    return index;
                }

                index = markerEnd;
            }
            else
            {
                index++;
            }
        }

        openMarkerStart = -1;

        return index;
    }

    // Returns the index after the marker, or -1 when its code has no end, neither as written nor as JSON.
    private int ReadMarker(int codeStart)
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
