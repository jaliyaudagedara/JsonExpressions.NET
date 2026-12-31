using System.Text;
using System.Text.Json;

namespace JsonExpressions.NET;

/// <summary>
/// Gives the string values of valid JSON text as they are typed there, between their quotes. The text is read when a
/// string is first asked for, and each part of it once.
/// </summary>
internal sealed class TypedStrings
{
    private readonly string _json;

    private byte[]? _utf8Json;

    private JsonReaderState _jsonReaderState;

    private int _readLength;

    private int _readCount;

    public TypedStrings(string json)
    {
        _json = json;
    }

    /// <summary>
    /// Gives a string value. Ask for the strings in the order of the text.
    /// </summary>
    /// <param name="index">The number of string values before it in the text.</param>
    /// <returns>The string, or an empty one when the text has no string value at the index.</returns>
    public string Read(int index)
    {
        _utf8Json ??= Encoding.UTF8.GetBytes(_json);
        Utf8JsonReader jsonReader = new(_utf8Json.AsSpan(_readLength), isFinalBlock: true, _jsonReaderState);
        string typed = string.Empty;

        while (jsonReader.Read())
        {
            if (jsonReader.TokenType == JsonTokenType.String && _readCount++ == index)
            {
                typed = Encoding.UTF8.GetString(jsonReader.ValueSpan);
                break;
            }
        }

        _readLength += (int)jsonReader.BytesConsumed;
        _jsonReaderState = jsonReader.CurrentState;

        return typed;
    }
}
