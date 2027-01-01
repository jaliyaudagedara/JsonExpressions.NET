using System.Text.Json;

namespace JsonExpressions.NET;

/// <summary>
/// Reads text that is not valid JSON because of the code in its markers: the code of each marker is taken as it is
/// written, with its quotes, backslashes and line breaks. Everything else keeps the rules of JSON.
/// </summary>
internal sealed class MarkersAsWritten
{
    private readonly string _json;

    private readonly IExpressionLanguage _language;

    private readonly JsonRewrite _jsonRewrite;

    private MarkersAsWritten(string json, IExpressionLanguage language, JsonRewrite jsonRewrite)
    {
        _json = json;
        _language = language;
        _jsonRewrite = jsonRewrite;
    }

    /// <summary>
    /// Writes the code of every marker in a string value as JSON. It stops at the first marker without an end, so text
    /// without any end is read once.
    /// </summary>
    /// <param name="json">The text.</param>
    /// <param name="language">The language, which finds the end of each marker.</param>
    /// <param name="jsonRewrite">Gets the code as JSON.</param>
    /// <returns>The index of the marker for which the language finds no end, or -1.</returns>
    public static int Read(string json, IExpressionLanguage language, JsonRewrite jsonRewrite)
    {
        return new MarkersAsWritten(json, language, jsonRewrite).ReadDocument();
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
                int codeStart = index + StringValueParser.MarkerStart.Length;
                int codeEnd = ExpressionEnd.Find(_language, _json, codeStart);

                if (codeEnd < 0)
                {
                    openMarkerStart = index;

                    return index;
                }

                WriteAsJson(codeStart, codeEnd - codeStart);
                index = codeEnd + StringValueParser.MarkerEnd.Length;
            }
            else
            {
                index++;
            }
        }

        openMarkerStart = -1;

        return index;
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
