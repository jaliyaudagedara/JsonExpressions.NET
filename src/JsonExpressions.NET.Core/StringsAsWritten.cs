using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace JsonExpressions.NET;

/// <summary>
/// Gives the string values of valid JSON text as they are written there, between their quotes. The text is read when a
/// string is first needed, and each part of it once.
/// </summary>
internal sealed class StringsAsWritten
{
    private readonly string _json;

    private readonly bool _hasEscapedSlash;

    private byte[]? _utf8Json;

    private JsonReaderState _jsonReaderState;

    private int _readLength;

    private int _readCount;

    private string _lastString = string.Empty;

    public StringsAsWritten(string json)
    {
        _json = json;
        _hasEscapedSlash = json.Contains("\\/", StringComparison.Ordinal);
    }

    /// <summary>
    /// Returns whether a person typed the slashes of a string value, with a backslash before some of them.
    /// </summary>
    /// <param name="index">The number of string values before it in the text.</param>
    /// <param name="value">The string value.</param>
    public bool HasTypedSlashes(int index, string value)
    {
        return _hasEscapedSlash
            && value.Contains('/', StringComparison.Ordinal)
            && JsonStringContent.HasTypedSlashes(Read(index));
    }

    /// <summary>
    /// Gives a string value. Ask for the strings in the order of the text: only the last one can be read again.
    /// </summary>
    /// <param name="index">The number of string values before it in the text.</param>
    public string Read(int index)
    {
        if (index == _readCount - 1)
        {
            return _lastString;
        }

        _utf8Json ??= Encoding.UTF8.GetBytes(_json);
        Utf8JsonReader jsonReader = new(_utf8Json.AsSpan(_readLength), isFinalBlock: true, _jsonReaderState);

        while (jsonReader.Read())
        {
            if (jsonReader.TokenType == JsonTokenType.String && _readCount++ == index)
            {
                _readLength += (int)jsonReader.BytesConsumed;
                _jsonReaderState = jsonReader.CurrentState;

                _lastString = Encoding.UTF8.GetString(jsonReader.ValueSpan);

                return _lastString;
            }
        }

        throw new UnreachableException($"The text has no string value at the index {index}.");
    }
}
