using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using JsonExpressions.NET.CSharp.Values;

namespace JsonExpressions.NET.CSharp;

/// <summary>
/// A value from the data of a C# expression. A JSON null and a missing property are both <see langword="null"/>.
/// </summary>
/// <remarks>
/// It is read-only. Numbers are calculated as <see cref="decimal"/>. Converting it to a type that does not fit throws
/// an <see cref="InvalidOperationException"/> or an <see cref="OverflowException"/>.
/// </remarks>
[JsonConverter(typeof(JsonExpressionValueConverter))]
public sealed partial class JsonExpressionValue :
    IEnumerable<JsonExpressionValue?>,
    IComparable<JsonExpressionValue>,
    IComparable,
    IEquatable<JsonExpressionValue>,
    IFormattable
{
    private readonly JsonValueKind _kind;

    private JsonExpressionValue(JsonNode node)
    {
        Node = node;
        _kind = node.GetValueKind();
    }

    internal JsonNode Node { get; }

    internal string Text => _kind == JsonValueKind.String
        ? ReadText(Node.AsValue())
        : throw CreateWrongKindException("a string");

    private JsonArray ArrayNode => _kind == JsonValueKind.Array
        ? Node.AsArray()
        : throw CreateWrongKindException("an array");

    private string NumberText => _kind == JsonValueKind.Number
        ? Node.ToJsonString()
        : throw CreateWrongKindException("a number");

    private JsonNumber ExactNumber => JsonNumber.Parse(NumberText);

    private bool Boolean => _kind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw CreateWrongKindException("a boolean"),
    };

    /// <summary>
    /// Gets a property of an object, or <see langword="null"/> when it is missing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value is not an object.</exception>
    public JsonExpressionValue? this[string name] => _kind == JsonValueKind.Object
        ? FromNode(Node[name])
        : throw CreateWrongKindException("an object");

    /// <summary>
    /// Gets an item of an array.
    /// </summary>
    /// <param name="index">The position, from zero.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is nothing at that position.</exception>
    /// <exception cref="InvalidOperationException">The value is not an array.</exception>
    public JsonExpressionValue? this[int index] => FromNode(ArrayNode[index]);

    /// <summary>
    /// Gets an item of an array, also counted from the end, as in <c>[^1]</c>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is nothing at that position.</exception>
    /// <exception cref="InvalidOperationException">The value is not an array.</exception>
    public JsonExpressionValue? this[Index index] => this[index.GetOffset(ArrayNode.Count)];

    /// <summary>
    /// Gets the property or item that another value selects: a string is a name, and a number is a position.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is nothing at that position.</exception>
    /// <exception cref="InvalidOperationException">The key is null or missing, or does not fit the value.</exception>
    /// <exception cref="OverflowException">The position does not fit in an <see cref="int"/>.</exception>
    public JsonExpressionValue? this[JsonExpressionValue key] => Require(key)._kind == JsonValueKind.String
        ? this[key.Text]
        : this[(int)key];

    /// <summary>
    /// Gives a node as the type that expressions use.
    /// </summary>
    /// <param name="node">The node. It is not copied, so don't change it while the result is in use.</param>
    /// <returns>The value, or <see langword="null"/> for a JSON null.</returns>
    public static JsonExpressionValue? FromNode(JsonNode? node)
    {
        return node?.GetValueKind() switch
        {
            null or JsonValueKind.Null => null,

            // A value that wraps a .NET object or list has no properties or items to read until it is JSON.
            JsonValueKind.Object or JsonValueKind.Array when node is JsonValue =>
                new JsonExpressionValue(JsonNode.Parse(node.ToJsonString())!),
            _ => new JsonExpressionValue(node),
        };
    }

    /// <summary>
    /// Gets a property of an object, or <see langword="null"/> when it is missing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value is null or missing, or is not an object.</exception>
    // Public, because the generated code calls it from another assembly.
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static JsonExpressionValue? GetProperty(JsonExpressionValue? value, string name)
    {
        if (value is null)
        {
            throw CreateNothingBeforeException("read", name);
        }

        return value._kind == JsonValueKind.Object
            ? value[name]
            : throw new InvalidOperationException(
                $"Cannot read '{name}': the value before it is {Describe(value._kind)}, not an object.");
    }

    /// <inheritdoc/>
    public bool Equals(JsonExpressionValue? other)
    {
        // Values can be nested deeper than the stack, and a stack overflow ends the process.
        RuntimeHelpers.EnsureSufficientExecutionStack();

        if (other is null || _kind != other._kind)
        {
            return false;
        }

        return _kind switch
        {
            JsonValueKind.String => Text == other.Text,
            JsonValueKind.Number => ExactNumber == other.ExactNumber,
            JsonValueKind.Object => HasSameProperties(Node.AsObject(), other.Node.AsObject()),
            JsonValueKind.Array => Items().SequenceEqual(other.Items()),
            _ => true,
        };
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as JsonExpressionValue);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();

        return _kind switch
        {
            JsonValueKind.String => Text.GetHashCode(StringComparison.Ordinal),
            JsonValueKind.Number => ExactNumber.GetHashCode(),

            // Added, because the order of an object's properties does not matter to Equals.
            JsonValueKind.Object => ReadProperties()
                .Aggregate(
                    0,
                    (sum, property) => unchecked(sum + HashCode.Combine(property.Key, property.Value))),
            JsonValueKind.Array => Items().Aggregate(0, HashCode.Combine),
            _ => _kind.GetHashCode(),
        };
    }

    /// <summary>
    /// Gives a string as it is, and any other value as its JSON text.
    /// </summary>
    public override string ToString()
    {
        return _kind == JsonValueKind.String ? Text : Node.ToJsonString(JsonOptions.Write);
    }

    /// <inheritdoc/>
    string IFormattable.ToString(string? format, IFormatProvider? formatProvider)
    {
        IFormatProvider provider = formatProvider ?? CultureInfo.InvariantCulture;

        if (string.IsNullOrEmpty(format))
        {
            return _kind == JsonValueKind.Number ? WriteNumber(NumberFormatInfo.GetInstance(provider)) : ToString();
        }

        return _kind == JsonValueKind.Number
            ? ParseNumber().ToString(format, provider)
            : throw CreateFormatException(format);
    }

    /// <inheritdoc/>
    int IComparable<JsonExpressionValue>.CompareTo(JsonExpressionValue? other)
    {
        return other is null ? 1 : Compare(this, other);
    }

    /// <inheritdoc/>
    int IComparable.CompareTo(object? obj)
    {
        return obj switch
        {
            null => 1,
            JsonExpressionValue other => Compare(this, other),
            _ => throw new ArgumentException($"The value is not a {nameof(JsonExpressionValue)}.", nameof(obj)),
        };
    }

    /// <inheritdoc/>
    IEnumerator<JsonExpressionValue?> IEnumerable<JsonExpressionValue?>.GetEnumerator()
    {
        return Items().GetEnumerator();
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return Items().GetEnumerator();
    }

    internal static JsonExpressionValue RequireBeforeCall(JsonExpressionValue? value, string method)
    {
        return value ?? throw CreateNothingBeforeException("call", method);
    }

    internal IEnumerable<KeyValuePair<string, JsonExpressionValue?>> ReadProperties()
    {
        return _kind == JsonValueKind.Object
            ? Node.AsObject().Select(property => KeyValuePair.Create(property.Key, FromNode(property.Value)))
            : throw CreateWrongKindException("an object");
    }

    private decimal ParseNumber()
    {
        decimal number;
        try
        {
            number = decimal.Parse(NumberText, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (OverflowException exception)
        {
            throw new OverflowException(
                "The number is too large for decimal, which C# expressions calculate with. Use To<BigInteger>() "
                + "or To<double>().",
                exception);
        }

        // A decimal has 28 places after the point, and gives zero for a number that starts after them.
        if (number == 0 && ExactNumber.Sign != 0)
        {
            throw new OverflowException(
                "The number is too small for decimal, which C# expressions calculate with. Use To<double>().");
        }

        return number;
    }

    // The text of the JSON keeps every digit, also of a number that is too large for decimal.
    private string WriteNumber(NumberFormatInfo numberFormatInfo)
    {
        return NumberText
            .Replace("-", numberFormatInfo.NegativeSign, StringComparison.Ordinal)
            .Replace(".", numberFormatInfo.NumberDecimalSeparator, StringComparison.Ordinal);
    }

    private IEnumerable<JsonExpressionValue?> Items()
    {
        return ArrayNode.Select(FromNode);
    }

    private InvalidOperationException CreateFormatException(string format)
    {
        string advice = _kind == JsonValueKind.String ? " For a date, use To<DateTimeOffset>() first." : string.Empty;

        return new InvalidOperationException(
            $"The format '{format}' is for a number, but the value is {Describe(_kind)}.{advice}");
    }

    private InvalidOperationException CreateWrongKindException(string expected)
    {
        return new InvalidOperationException($"The value is {Describe(_kind)}, not {expected}.");
    }

    private static JsonExpressionValue Require(JsonExpressionValue? value)
    {
        return value ?? throw new InvalidOperationException(
            "The value is null or missing. Use '??' to give a default.");
    }

    private static int Compare(JsonExpressionValue left, JsonExpressionValue right)
    {
        return (left._kind, right._kind) switch
        {
            (JsonValueKind.Number, JsonValueKind.Number) =>
                left.ExactNumber.CompareTo(right.ExactNumber),
            (JsonValueKind.String, JsonValueKind.String) =>
                StringComparer.InvariantCulture.Compare(left.Text, right.Text),
            (JsonValueKind.True or JsonValueKind.False, JsonValueKind.True or JsonValueKind.False) =>
                left.Boolean.CompareTo(right.Boolean),
            _ => throw new InvalidOperationException(
                $"Cannot compare {Describe(left._kind)} with {Describe(right._kind)}."),
        };
    }

    private static bool HasSameProperties(JsonObject left, JsonObject right)
    {
        return left.Count == right.Count
            && left
                .All(property => right.TryGetPropertyValue(property.Key, out JsonNode? value)
                    && FromNode(property.Value) == FromNode(value));
    }

    // A node made in code can hold a char, which can be half of a character, or a DateTime or a Guid, which only its
    // JSON gives as a string.
    private static string ReadText(JsonValue value)
    {
        if (value.TryGetValue(out string? text))
        {
            return text;
        }

        return value.TryGetValue(out char character)
            ? character.ToString()
            : value.Deserialize<string>(JsonOptions.Read)!;
    }

    private static string Describe(JsonValueKind kind)
    {
        return kind switch
        {
            JsonValueKind.Object => "an object",
            JsonValueKind.Array => "an array",
            JsonValueKind.String => "a string",
            JsonValueKind.Number => "a number",
            _ => "a boolean",
        };
    }

    private static InvalidOperationException CreateNothingBeforeException(string action, string name)
    {
        return new InvalidOperationException(
            $"Cannot {action} '{name}': the value before it is null or missing. Use '?.' to get null instead.");
    }
}
