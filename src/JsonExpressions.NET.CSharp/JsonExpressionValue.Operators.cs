using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.CSharp;

/// <content>
/// Conversions and operators.
/// </content>
public sealed partial class JsonExpressionValue
{
    /// <summary>
    /// Gives a <see cref="int"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(int value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="long"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(long value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="ulong"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(ulong value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="decimal"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(decimal value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="double"/> as JSON. NaN and infinity throw when the result is used.
    /// </summary>
    public static implicit operator JsonExpressionValue(double value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="bool"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(bool value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="byte"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(byte value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="ushort"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(ushort value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="uint"/> as JSON.
    /// </summary>
    public static implicit operator JsonExpressionValue(uint value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="float"/> as JSON. NaN and infinity throw when the result is used.
    /// </summary>
    public static implicit operator JsonExpressionValue(float value)
    {
        return new JsonExpressionValue(JsonValue.Create(value));
    }

    /// <summary>
    /// Gives a <see cref="char"/> as a JSON string.
    /// </summary>
    public static implicit operator JsonExpressionValue(char value)
    {
        // As a string, because System.Text.Json cannot write a char that is half of a character.
        return value.ToString();
    }

    /// <summary>
    /// Gives a <see cref="string"/> as JSON.
    /// </summary>
    [return: NotNullIfNotNull(nameof(value))]
    public static implicit operator JsonExpressionValue?(string? value)
    {
        return FromNode(value);
    }

    /// <summary>
    /// Gives a number as a <see cref="decimal"/>.
    /// </summary>
    public static implicit operator decimal(JsonExpressionValue? value)
    {
        return Require(value).ParseNumber();
    }

    /// <summary>
    /// Gives a number as a nullable <see cref="decimal"/>.
    /// </summary>
    public static explicit operator decimal?(JsonExpressionValue? value)
    {
        return value is null ? null : (decimal)value;
    }

    /// <summary>
    /// Gives a string as a <see cref="string"/>, and null or missing as <see langword="null"/>.
    /// </summary>
    public static implicit operator string?(JsonExpressionValue? value)
    {
        return value?.Text;
    }

    /// <summary>
    /// Gives a boolean as a <see cref="bool"/>.
    /// </summary>
    public static implicit operator bool(JsonExpressionValue? value)
    {
        return Require(value).Boolean;
    }

    /// <summary>
    /// Gives a boolean as a nullable <see cref="bool"/>.
    /// </summary>
    public static explicit operator bool?(JsonExpressionValue? value)
    {
        return value is null ? null : (bool)value;
    }

    /// <summary>
    /// Gives an integer as an <see cref="sbyte"/>.
    /// </summary>
    public static explicit operator sbyte(JsonExpressionValue? value)
    {
        return decimal.ToSByte(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="sbyte"/>.
    /// </summary>
    public static explicit operator sbyte?(JsonExpressionValue? value)
    {
        return value is null ? null : (sbyte)value;
    }

    /// <summary>
    /// Gives an integer as a <see cref="byte"/>.
    /// </summary>
    public static explicit operator byte(JsonExpressionValue? value)
    {
        return decimal.ToByte(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="byte"/>.
    /// </summary>
    public static explicit operator byte?(JsonExpressionValue? value)
    {
        return value is null ? null : (byte)value;
    }

    /// <summary>
    /// Gives an integer as a <see cref="short"/>.
    /// </summary>
    public static explicit operator short(JsonExpressionValue? value)
    {
        return decimal.ToInt16(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="short"/>.
    /// </summary>
    public static explicit operator short?(JsonExpressionValue? value)
    {
        return value is null ? null : (short)value;
    }

    /// <summary>
    /// Gives an integer as a <see cref="ushort"/>.
    /// </summary>
    public static explicit operator ushort(JsonExpressionValue? value)
    {
        return decimal.ToUInt16(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="ushort"/>.
    /// </summary>
    public static explicit operator ushort?(JsonExpressionValue? value)
    {
        return value is null ? null : (ushort)value;
    }

    /// <summary>
    /// Gives an integer as an <see cref="int"/>.
    /// </summary>
    public static explicit operator int(JsonExpressionValue? value)
    {
        return decimal.ToInt32(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="int"/>.
    /// </summary>
    public static explicit operator int?(JsonExpressionValue? value)
    {
        return value is null ? null : (int)value;
    }

    /// <summary>
    /// Gives an integer as a <see cref="uint"/>.
    /// </summary>
    public static explicit operator uint(JsonExpressionValue? value)
    {
        return decimal.ToUInt32(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="uint"/>.
    /// </summary>
    public static explicit operator uint?(JsonExpressionValue? value)
    {
        return value is null ? null : (uint)value;
    }

    /// <summary>
    /// Gives an integer as a <see cref="long"/>.
    /// </summary>
    public static explicit operator long(JsonExpressionValue? value)
    {
        return decimal.ToInt64(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="long"/>.
    /// </summary>
    public static explicit operator long?(JsonExpressionValue? value)
    {
        return value is null ? null : (long)value;
    }

    /// <summary>
    /// Gives an integer as a <see cref="ulong"/>.
    /// </summary>
    public static explicit operator ulong(JsonExpressionValue? value)
    {
        return decimal.ToUInt64(RequireInteger(value));
    }

    /// <summary>
    /// Gives an integer as a nullable <see cref="ulong"/>.
    /// </summary>
    public static explicit operator ulong?(JsonExpressionValue? value)
    {
        return value is null ? null : (ulong)value;
    }

    /// <summary>
    /// Gives a number as the nearest <see cref="float"/>, or infinity when too large.
    /// </summary>
    public static explicit operator float(JsonExpressionValue? value)
    {
        return float.Parse(Require(value).NumberText, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Gives a number as the nearest nullable <see cref="float"/>, or infinity when too large.
    /// </summary>
    public static explicit operator float?(JsonExpressionValue? value)
    {
        return value is null ? null : (float)value;
    }

    /// <summary>
    /// Gives a number as the nearest <see cref="double"/>, or infinity when too large.
    /// </summary>
    public static explicit operator double(JsonExpressionValue? value)
    {
        return double.Parse(Require(value).NumberText, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Gives a number as the nearest nullable <see cref="double"/>, or infinity when too large.
    /// </summary>
    public static explicit operator double?(JsonExpressionValue? value)
    {
        return value is null ? null : (double)value;
    }

    /// <summary>
    /// Joins text when either value is a string, with null as empty text, or adds two numbers.
    /// </summary>
    // Without it, C# cannot choose between the conversions to decimal and to string.
    public static JsonExpressionValue operator +(JsonExpressionValue? left, JsonExpressionValue? right)
    {
        return left?._kind == JsonValueKind.String || right?._kind == JsonValueKind.String
            ? $"{left}{right}"
            : Require(left).ParseNumber() + Require(right).ParseNumber();
    }

    /// <summary>
    /// Tells whether two values hold the same data, or both are null or missing.
    /// </summary>
    public static bool operator ==(JsonExpressionValue? left, JsonExpressionValue? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>
    /// Tells whether two values hold different data, or only one is null or missing.
    /// </summary>
    public static bool operator !=(JsonExpressionValue? left, JsonExpressionValue? right)
    {
        return !(left == right);
    }

    private static decimal RequireInteger(JsonExpressionValue? value)
    {
        value = Require(value);

        return value.ExactNumber.IsInteger
            ? value.ParseNumber()
            : throw new InvalidOperationException(
                "The number is not an integer. Use Math.Round or Math.Truncate first.");
    }
}
