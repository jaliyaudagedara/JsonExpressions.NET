using System.Buffers;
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
using JsonExpressions.NET.JavaScript.Engines;
using JsonExpressions.NET.JavaScript.Errors;

namespace JsonExpressions.NET.JavaScript.Values;

/// <summary>
/// Gives each variable to an engine as plain JavaScript values, never as the <see cref="JsonNode"/> of the app.
/// </summary>
/// <remarks>
/// A variable is converted when an expression first reads it, so a large one costs nothing where it is not used.
/// An integer that JavaScript can't hold exactly becomes a <c>BigInt</c>. The text of a number that JavaScript would
/// write differently goes to <see cref="NumberSources"/>.
/// </remarks>
internal sealed class VariableBinder
{
    private const long MaxSafeInteger = 9_007_199_254_740_991;

    // Jint writes a BigInt as text with BigInteger.ToString, whose time grows with the square of the digits.
    private const int MaxBigIntDigits = 1_000;

    private readonly Engine _engine;

    private readonly NumberSources _numberSources;

    private readonly OperationDeadlineConstraint _deadline;

    private readonly JsonDocumentOptions _documentOptions;

    private readonly ArrayBufferWriter<byte> _jsonBuffer = new();

    public VariableBinder(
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
            AllowDuplicateProperties = false,
        };
    }

    // The code is already in the engine. Its names are taken, because one name means one thing to an expression.
    public void Bind(IReadOnlyDictionary<string, JsonNode?> variables, PreparedCode code)
    {
        foreach ((string name, JsonNode? node) in variables)
        {
            if (ReservedNames.Contains(name))
            {
                throw VariableErrors.CreateReservedNameException(name);
            }

            if (code.FindKind(name) is string kind)
            {
                throw VariableErrors.CreateNameTakenException(kind, name);
            }

            _engine.Advanced.AddLazyGlobal(name, _ => ToJavaScript(name, node));
        }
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
        _jsonBuffer.ResetWrittenCount();
        try
        {
            using (Utf8JsonWriter jsonWriter = new(_jsonBuffer))
            {
                node.WriteTo(jsonWriter);
            }

            return JsonDocument.Parse(_jsonBuffer.WrittenMemory, _documentOptions);
        }
        catch (Exception exception)
        {
            // Any type: a value can wrap a .NET object, whose converters run here.
            throw VariableErrors.CreateCannotBindException(name, exception);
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
