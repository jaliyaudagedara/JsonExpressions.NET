using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using JsonExpressions.NET.CSharp.Compiling;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// Writes any value an expression can give as JSON.
/// </summary>
/// <remarks>
/// <para>
/// A dictionary is an object, any other sequence is an array, and everything else is written as System.Text.Json
/// writes it, except for values that JSON cannot show, such as a function, which are refused.
/// </para>
/// <para>
/// An anonymous type of an expression is written with reflection, also in a collection or a
/// <see cref="KeyValuePair{TKey, TValue}"/>. System.Text.Json keeps every type it has seen, and the assembly of the
/// expression could then never be unloaded.
/// </para>
/// <para>
/// Any other generic class that holds an anonymous type is given to System.Text.Json, because only that follows the
/// attributes of the class. The assembly of the expression then stays loaded.
/// </para>
/// </remarks>
internal sealed class ResultWriter
{
    /// <summary>
    /// What is wrong with a function as the result or inside it, to say after "The result is" or "The result holds".
    /// </summary>
    public const string FunctionProblem = "a function, which cannot be written as JSON. Add () to call it.";

    private const int QuotesLength = 2;

    // Throws instead of writing U+FFFD for an unpaired surrogate.
    private static readonly UTF8Encoding _strictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private readonly Utf8JsonWriter _jsonWriter;

    private readonly LengthLimitedBuffer? _buffer;

    // Without the buffer, for a value inside an app's class, the length is checked only after a value is written.
    public ResultWriter(Utf8JsonWriter jsonWriter, LengthLimitedBuffer? buffer = null)
    {
        _jsonWriter = jsonWriter;
        _buffer = buffer;
    }

    // Each value is flushed, because the buffer checks the length and the token only then.
    public void Write(object? value)
    {
        switch (value)
        {
            case null:
                _jsonWriter.WriteNullValue();
                break;
            case JsonExpressionValue data:
                Write(data.Node);
                break;
            case JsonObject jsonObject:
                WriteJsonObject(jsonObject);
                break;
            case JsonValue jsonValue:
                WriteJsonValue(jsonValue);
                break;
            case string text:
                WriteText(text);
                break;
            case char character:
                WriteText(character.ToString());
                break;

            // For .NET, an sbyte[] and an array of an enum based on byte are also a byte[].
            case byte[] bytes when value.GetType() == typeof(byte[]):
                _buffer?.ThrowIfTooLong(((bytes.LongLength + 2) / 3 * 4) + QuotesLength);
                _jsonWriter.WriteBase64StringValue(bytes);
                break;
            case IEnumerable when HasOwnConverter(value.GetType()):
                WriteOther(value);
                break;
            case IDictionary dictionary:
                WriteDictionary(dictionary);
                break;
            case IEnumerable pairs when IsGenericDictionary(value.GetType()):
                WritePairs(pairs);
                break;
            case IEnumerable items:
                WriteArray(items);
                break;
            default:
                WriteOther(value);
                break;
        }

        _jsonWriter.Flush();
    }

    /// <summary>
    /// Writes a value that System.Text.Json found inside an app's class. A list or dictionary of the app stays with
    /// System.Text.Json, which writes its items by their declared type.
    /// </summary>
    public void WriteInsideClass(object value)
    {
        if (value is IEnumerable and not (string or JsonExpressionValue or JsonNode)
            && !HoldsTypeMadeByExpression(value.GetType()))
        {
            WriteOther(value);
        }
        else
        {
            Write(value);
        }
    }

    /// <summary>
    /// Whether System.Text.Json would write the values of a type, but not as anything useful.
    /// </summary>
    public static bool IsTupleOrTask(Type type)
    {
        return type.IsAssignableTo(typeof(ITuple)) || IsTask(type);
    }

    public void WriteName(object key)
    {
        string name = GetName(key);
        CheckText(name);
        _jsonWriter.WritePropertyName(name);
    }

    private void WriteText(string text)
    {
        CheckText(text);
        _jsonWriter.WriteStringValue(text);
    }

    private void CheckText(string text)
    {
        _buffer?.ThrowIfTooLong(text.Length + QuotesLength);
        try
        {
            _strictUtf8.GetByteCount(text);
        }
        catch (EncoderFallbackException exception)
        {
            throw new InvalidOperationException("The result holds a string with an unpaired surrogate.", exception);
        }
    }

    private void WriteJsonValue(JsonValue value)
    {
        if (value.GetValueKind() == JsonValueKind.String)
        {
            WriteText(JsonExpressionValue.FromNode(value)!.Text);
        }
        else
        {
            value.WriteTo(_jsonWriter);
        }
    }

    private void WriteJsonObject(JsonObject jsonObject)
    {
        _jsonWriter.WriteStartObject();
        foreach ((string name, JsonNode? value) in jsonObject)
        {
            WriteProperty(name, value);
        }

        _jsonWriter.WriteEndObject();
    }

    private void WriteArray(IEnumerable items)
    {
        _jsonWriter.WriteStartArray();
        foreach (object? item in items)
        {
            Write(item);
        }

        _jsonWriter.WriteEndArray();
    }

    private void WriteDictionary(IDictionary dictionary)
    {
        _jsonWriter.WriteStartObject();
        foreach (DictionaryEntry entry in dictionary)
        {
            WriteProperty(entry.Key, entry.Value);
        }

        _jsonWriter.WriteEndObject();
    }

    // For a dictionary such as ExpandoObject, which has only the generic interface.
    private void WritePairs(IEnumerable pairs)
    {
        _jsonWriter.WriteStartObject();
        foreach (object pair in pairs)
        {
            Type type = pair.GetType();
            WriteProperty(
                type.GetProperty(nameof(KeyValuePair<,>.Key))!.GetValue(pair)!,
                type.GetProperty(nameof(KeyValuePair<,>.Value))!.GetValue(pair));
        }

        _jsonWriter.WriteEndObject();
    }

    private void WriteProperty(object key, object? value)
    {
        WriteName(key);
        Write(value);
    }

    private void WriteOther(object value)
    {
        Type type = value.GetType();
        ThrowIfNotJson(value, type);

        if (IsMadeByExpression(type) || IsGeneric(type, typeof(KeyValuePair<,>)))
        {
            WriteProperties(value, type);
        }
        else if (type == typeof(object))
        {
            // System.Text.Json would give it back to ResultConverter.
            _jsonWriter.WriteStartObject();
            _jsonWriter.WriteEndObject();
        }
        else
        {
            JsonSerializer.Serialize(_jsonWriter, value, type, JsonOptions.Write);
        }
    }

    private void WriteProperties(object value, Type type)
    {
        _jsonWriter.WriteStartObject();

        foreach (PropertyInfo property in type.GetProperties())
        {
            WriteProperty(property.Name, property.GetValue(value));
        }

        _jsonWriter.WriteEndObject();
    }

    // JSON has no number for NaN or for an infinity.
    private static double? FindNotFinite(object value)
    {
        double? number = value switch
        {
            double wide => wide,
            float narrow => narrow,
            Half half => (double)half,
            _ => null,
        };

        return number is null || double.IsFinite(number.Value) ? null : number;
    }

    private static void ThrowIfNotJson(object value, Type type)
    {
        string? problem = value switch
        {
            Delegate => FunctionProblem,
            Exception => "an exception, which cannot be written as JSON. Throw it, or return its message.",
            ITuple => "a tuple, whose names are lost in JSON. Use new { ... } instead.",
            _ when IsTask(type) => "a task, which cannot be written as JSON. Return the task's value instead.",
            _ when FindNotFinite(value) is double number =>
                $"{number.ToString(CultureInfo.InvariantCulture)}, which is not a number in JSON.",
            _ => null,
        };

        if (problem is not null)
        {
            throw new InvalidOperationException($"The result holds {problem}");
        }
    }

    // An enum by its name, as in System.Text.Json, and any other key by the text of its JSON value.
    private static string GetName(object key)
    {
        Type type = key.GetType();

        return key switch
        {
            string text => text,
            char character => character.ToString(),
            JsonExpressionValue { Node: JsonValue } data => data.ToString(),
            Enum => key.ToString()!,
            JsonExpressionValue or IEnumerable => throw CreateKeyException(),
            _ when IsMadeByExpression(type) => throw CreateKeyException(),
            _ => JsonSerializer.SerializeToNode(key, type, JsonOptions.Write) is JsonValue jsonValue
                ? JsonExpressionValue.FromNode(jsonValue)!.ToString()
                : throw CreateKeyException(),
        };
    }

    private static InvalidOperationException CreateKeyException()
    {
        return new InvalidOperationException(
            "The result holds a dictionary whose keys cannot be property names. Use text or numbers as keys.");
    }

    // Type.IsCollectible is also true for the types of an app that is a plugin, and for a generic class of the app that
    // holds an anonymous type.
    private static bool IsMadeByExpression(Type type)
    {
        return AssemblyLoader.HasLoaded(type.Assembly);
    }

    // For an array, the arguments are those of the type of its items.
    private static bool HoldsTypeMadeByExpression(Type type)
    {
        return IsMadeByExpression(type) || type.GetGenericArguments().Any(HoldsTypeMadeByExpression);
    }

    private static bool HasOwnConverter(Type type)
    {
        return type.IsDefined(typeof(JsonConverterAttribute), inherit: false);
    }

    private static bool IsGenericDictionary(Type type)
    {
        return type.GetInterfaces().Any(
            contract => IsGeneric(contract, typeof(IDictionary<,>))
                || IsGeneric(contract, typeof(IReadOnlyDictionary<,>)));
    }

    private static bool IsTask(Type type)
    {
        return type.IsAssignableTo(typeof(Task)) || type == typeof(ValueTask) || IsGeneric(type, typeof(ValueTask<>));
    }

    private static bool IsGeneric(Type type, Type definition)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == definition;
    }
}
