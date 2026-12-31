using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace JsonExpressions.NET;

/// <summary>
/// Gives the string values of valid JSON text as they are written there, between their quotes. The text is read when a
/// string is first asked for, and each part of it once.
/// </summary>
internal sealed class StringsAsWritten
{
    private readonly string _json;

    private byte[]? _utf8Json;

    private JsonReaderState _jsonReaderState;

    private int _readLength;

    private int _readCount;

    public StringsAsWritten(string json)
    {
        _json = json;
    }

    /// <summary>
    /// Gives a string value. Ask for the strings in the order of the text.
    /// </summary>
    /// <param name="index">The number of string values before it in the text.</param>
    public string Read(int index)
    {
        _utf8Json ??= Encoding.UTF8.GetBytes(_json);
        Utf8JsonReader jsonReader = new(_utf8Json.AsSpan(_readLength), isFinalBlock: true, _jsonReaderState);

        while (jsonReader.Read())
        {
            if (jsonReader.TokenType == JsonTokenType.String && _readCount++ == index)
            {
                _readLength += (int)jsonReader.BytesConsumed;
                _jsonReaderState = jsonReader.CurrentState;

                return Encoding.UTF8.GetString(jsonReader.ValueSpan);
            }
        }

        throw new UnreachableException($"The text has no string value at the index {index}.");
    }
}
