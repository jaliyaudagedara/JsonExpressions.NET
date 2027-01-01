using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// Reads and writes a <see cref="BigInteger"/> as a JSON number. System.Text.Json has no converter for it.
/// </summary>
internal sealed class BigIntegerConverter : JsonConverter<BigInteger>
{
    // Reading and writing take time that grows with the square of the digits, and neither can be cancelled. A few
    // characters, such as 1e999999999, can stand for a very long integer.
    private const int MaxDigits = 10_000;

    public override BigInteger Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.Number)
        {
            throw new JsonException("The value is not a number.");
        }

        // Never a ValueSequence, because only nodes are read, and each is one piece of text.
        JsonNumber number = JsonNumber.Parse(Encoding.UTF8.GetString(reader.ValueSpan));

        if (!number.IsInteger)
        {
            throw new JsonException("The number is not an integer.");
        }

        if (number.IntegerLength > MaxDigits)
        {
            throw new JsonException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The number is too long for a {nameof(BigInteger)}: the limit is {MaxDigits:N0} digits."));
        }

        string digits = number.Digits.PadRight((int)number.IntegerLength, '0');

        return number.Sign * BigInteger.Parse($"0{digits}", NumberStyles.None, CultureInfo.InvariantCulture);
    }

    public override void Write(Utf8JsonWriter writer, BigInteger value, JsonSerializerOptions options)
    {
        writer.WriteRawValue(GetText(value));
    }

    public override void WriteAsPropertyName(Utf8JsonWriter writer, BigInteger value, JsonSerializerOptions options)
    {
        writer.WritePropertyName(GetText(value));
    }

    private static string GetText(BigInteger value)
    {
        if (value.GetBitLength() > JsonLimits.MaxIntegerBits)
        {
            throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The result holds a {nameof(BigInteger)} that is too long to write: the limit is about "
                    + $"{MaxDigits:N0} digits."));
        }

        return value.ToString(CultureInfo.InvariantCulture);
    }
}
