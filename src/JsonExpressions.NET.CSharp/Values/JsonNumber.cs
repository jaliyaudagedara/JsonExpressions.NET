using System.Globalization;
using System.Numerics;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// The exact value of a JSON number of any size, for comparing: <c>1.0</c>, <c>1</c> and <c>10e-1</c> are equal.
/// </summary>
/// <param name="Sign">-1, 0 or 1.</param>
/// <param name="Digits">The digits, without zeros at the start and the end. Empty for zero.</param>
/// <param name="IntegerLength">
/// Where the decimal point is, counted from the first digit: 3 for <c>123.4</c>, and -1 for <c>0.01</c>.
/// </param>
internal readonly record struct JsonNumber(int Sign, string Digits, BigInteger IntegerLength) : IComparable<JsonNumber>
{
    // Reading an exponent takes time that grows with the square of its digits, and cannot be cancelled.
    private const int MaxExponentDigits = 1000;

    public bool IsInteger => Digits.Length <= IntegerLength;

    public static JsonNumber Parse(string text)
    {
        int sign = text[0] == '-' ? -1 : 1;
        int start = sign < 0 ? 1 : 0;
        int exponentStart = text.IndexOfAny(['e', 'E']);
        int end = exponentStart < 0 ? text.Length : exponentStart;
        int point = text.IndexOf('.', StringComparison.Ordinal);
        int integerEnd = point < 0 ? end : point;

        string allDigits = point < 0 ? text[start..end] : text[start..point] + text[(point + 1)..end];
        string digits = allDigits.TrimStart('0');

        if (digits.Length == 0)
        {
            return new JsonNumber(0, string.Empty, 0);
        }

        BigInteger exponent = exponentStart < 0 ? 0 : ParseExponent(text.AsSpan(exponentStart + 1));
        int leadingZeros = allDigits.Length - digits.Length;

        return new JsonNumber(sign, digits.TrimEnd('0'), exponent + integerEnd - start - leadingZeros);
    }

    public int CompareTo(JsonNumber other)
    {
        if (Sign != other.Sign)
        {
            return Sign.CompareTo(other.Sign);
        }

        int length = IntegerLength.CompareTo(other.IntegerLength);

        return Sign * (length != 0 ? length : string.CompareOrdinal(Digits, other.Digits));
    }

    private static BigInteger ParseExponent(ReadOnlySpan<char> text)
    {
        if (text.TrimStart("+-0").Length > MaxExponentDigits)
        {
            throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The number's exponent is longer than the limit of {MaxExponentDigits:N0} digits."));
        }

        return BigInteger.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
    }
}
