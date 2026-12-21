using System.Buffers;
using System.Collections.Frozen;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jint;
using Jint.Constraints;
using Jint.Native;
using Jint.Runtime;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Gives each context value to an engine as plain JavaScript values, so expressions never reach the host's
/// <see cref="JsonNode"/>s.
/// </summary>
/// <remarks>
/// Each value is written out as JSON once and read back as a <see cref="JsonDocument"/>, which gives the source
/// text of every number, also for a value that wraps a .NET number. An integer within +/-(2^53 - 1) becomes a
/// number, and a longer one of up to 1,000 digits a <c>BigInt</c>, so it stays exact. Every other number becomes a
/// new <see cref="JsNumber"/> instance, and when JavaScript would write it differently, its source text is kept in
/// <see cref="NumberSources"/>. The time limit and cancellation are checked as the values are built, and a value
/// nested deeper than Jint's JSON parse depth cannot be bound.
/// </remarks>
internal sealed class ContextBinder
{
    private const long MaxSafeInteger = 9_007_199_254_740_991;

    // Jint writes a BigInt as text, such as in 'orders/' + id, with BigInteger.ToString. Its time grows with the
    // square of the digits.
    private const int MaxBigIntDigits = 1_000;

    private static readonly FrozenSet<string> _reservedNames = FrozenSet.Create(
        StringComparer.Ordinal,

        // Always read as JavaScript's own value, so the data would be silently ignored
        "this", "true", "false", "null", "undefined", "NaN", "Infinity",

        // Sets the global object's prototype instead of a variable
        "__proto__",

        // Followed by a property, such as class.x, a syntax error, so the data could not be read that way
        "break", "case", "catch", "class", "const", "continue", "debugger", "default", "delete", "do", "else",
        "enum", "export", "extends", "finally", "for", "function", "if", "import", "in", "instanceof", "new",
        "return", "super", "switch", "throw", "try", "typeof", "var", "void", "while", "with");

    private readonly Engine _engine;

    private readonly NumberSources _numberSources;

    private readonly OperationDeadlineConstraint _deadline;

    private readonly JsonDocumentOptions _documentOptions;

    private readonly ArrayBufferWriter<byte> _json = new();

    // maxDepth is Jint's JSON parse depth, so context data is held to the depth JSON.parse allows.
    public ContextBinder(
        Engine engine,
        int maxDepth,
        NumberSources numberSources,
        OperationDeadlineConstraint deadline)
    {
        _engine = engine;
        _numberSources = numberSources;
        _deadline = deadline;
        _documentOptions = new()
        {
            MaxDepth = maxDepth,
        };
    }

    public void Bind(ExpressionContext context)
    {
        foreach ((string name, JsonNode? node) in context.Data)
        {
            if (_reservedNames.Contains(name))
            {
                throw new ArgumentException(
                    $"The context name '{name}' is reserved in JavaScript. Give the data another name.");
            }

            _engine.SetValue(name, ToJavaScript(name, node));
        }
    }

    private static ArgumentException CannotBind(string name, Exception? innerException)
    {
        return new ArgumentException($"The context value '{name}' cannot be given to JavaScript.", innerException);
    }

    private JsValue ToJavaScript(string name, JsonNode? node)
    {
        if (node is null)
        {
            return JsValue.Null;
        }

        using JsonDocument document = Read(name, node);

        return Convert(document.RootElement);
    }

    private JsonDocument Read(string name, JsonNode node)
    {
        _json.ResetWrittenCount();
        try
        {
            using Utf8JsonWriter writer = new(_json);

            // Serializes a value that wraps a .NET object, whose converters can throw any exception.
            node.WriteTo(writer);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw CannotBind(name, exception);
        }

        try
        {
            return JsonDocument.Parse(_json.WrittenMemory, _documentOptions);
        }
        catch (JsonException)
        {
            // The JSON was just written, so reading it can fail only on the depth limit: a fault in the data.
            throw CannotBind(name, innerException: null);
        }
    }

    private JsValue Convert(JsonElement element)
    {
        _deadline.Check();

        return element.ValueKind switch
        {
            JsonValueKind.Object => ConvertObject(element),
            JsonValueKind.Array => ConvertArray(element),
            JsonValueKind.String => JsString.Create(element.GetString()!),
            JsonValueKind.Number => ConvertNumber(element),
            JsonValueKind.True => JsBoolean.True,
            JsonValueKind.False => JsBoolean.False,
            _ => JsValue.Null,
        };
    }

    // CreateFromEntries lets objects with the same keys share one layout, which keeps binding fast and small.
    private JsObject ConvertObject(JsonElement element)
    {
        KeyValuePair<string, JsValue>[] entries = new KeyValuePair<string, JsValue>[element.GetPropertyCount()];
        int index = 0;
        foreach (JsonProperty property in element.EnumerateObject())
        {
            entries[index++] = new(property.Name, Convert(property.Value));
        }

        return JsObject.CreateFromEntries(_engine, entries.AsSpan());
    }

    private JsArray ConvertArray(JsonElement element)
    {
        JsValue[] items = new JsValue[element.GetArrayLength()];
        int index = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            items[index++] = Convert(item);
        }

        return new JsArray(_engine, items);
    }

    private JsValue ConvertNumber(JsonElement element)
    {
        ReadOnlySpan<byte> text = JsonMarshal.GetRawUtf8Value(element);
        bool isInteger = text.IndexOfAny((byte)'.', (byte)'e', (byte)'E') < 0;
        bool isNegative = text[0] == '-';
        bool isNegativeZero = isNegative && text.Length == 2 && text[1] == '0';

        if (isInteger
            && !isNegativeZero
            && element.TryGetInt64(out long integer)
            && integer is >= -MaxSafeInteger and <= MaxSafeInteger)
        {
            return JsNumber.Create(integer);
        }

        string source = Encoding.UTF8.GetString(text);
        int digits = isNegative ? text.Length - 1 : text.Length;

        if (isInteger && !isNegativeZero && digits <= MaxBigIntDigits)
        {
            return new JsBigInt(BigInteger.Parse(source, CultureInfo.InvariantCulture));
        }

        // A new instance, never one Jint shares, so the source text belongs to this number alone.
        JsNumber number = new(double.Parse(source, NumberStyles.Float, CultureInfo.InvariantCulture));

        if (!string.Equals(source, TypeConverter.ToString(number), StringComparison.Ordinal))
        {
            _numberSources.Add(number, source);
        }

        return number;
    }
}
