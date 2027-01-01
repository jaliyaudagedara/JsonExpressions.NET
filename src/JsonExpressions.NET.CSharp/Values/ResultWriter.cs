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
/// An item of a collection and a property of an anonymous type are written by their declared type, as System.Text.Json
/// does, and not by their own class.
/// </para>
/// <para>
/// An anonymous type of an expression is written with reflection, also in a collection or a
/// <see cref="KeyValuePair{TKey, TValue}"/>. System.Text.Json keeps every type it has seen, and the assembly of the
/// expression could then never be unloaded.
/// </para>
/// <para>
/// Any other generic class or interface that holds an anonymous type is given to System.Text.Json, because only that
/// follows its attributes. The assembly of the expression then stays loaded.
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

    public void Write(object? value)
    {
        Write(value, declaredType: null);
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
            WriteOther(value, value.GetType());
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

    // Each value is flushed, because the buffer checks the length and the token only then.
    private void Write(object? value, Type? declaredType)
    {
        if (value is null)
        {
            _jsonWriter.WriteNullValue();
        }
        else
        {
            WriteValue(value, declaredType ?? value.GetType());
        }

        _jsonWriter.Flush();
    }

    private void WriteValue(object value, Type type)
    {
        switch (value)
        {
            case JsonExpressionValue data:
                Write(data.Node);
                break;
            case JsonObject jsonObject:
                WriteJsonObject(jsonObject);
                break;
            case JsonArray jsonArray:
                WriteArray(jsonArray, itemType: null);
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
            case IEnumerable when HasOwnConverter(type) || !type.IsAssignableTo(typeof(IEnumerable)):
                WriteOther(value, type);
                break;
            case IDictionary dictionary:
                WriteDictionary(dictionary, FindValueType(type));
                break;
            case IEnumerable pairs when IsGenericDictionary(value.GetType()):
                WritePairs(pairs, FindValueType(type));
                break;
            case IEnumerable items:
                WriteArray(items, FindItemType(type));
                break;
            default:
                WriteOther(value, type);
                break;
        }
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
            WriteProperty(name, value, declaredType: null);
        }

        _jsonWriter.WriteEndObject();
    }

    private void WriteArray(IEnumerable items, Type? itemType)
    {
        _jsonWriter.WriteStartArray();
        foreach (object? item in items)
        {
            Write(item, itemType);
        }

        _jsonWriter.WriteEndArray();
    }

    private void WriteDictionary(IDictionary dictionary, Type? valueType)
    {
        _jsonWriter.WriteStartObject();
        foreach (DictionaryEntry entry in dictionary)
        {
            WriteProperty(entry.Key, entry.Value, valueType);
        }

        _jsonWriter.WriteEndObject();
    }

    // For a dictionary such as ExpandoObject, which has only the generic interface.
    private void WritePairs(IEnumerable pairs, Type? valueType)
    {
        _jsonWriter.WriteStartObject();
        foreach (object pair in pairs)
        {
            Type type = pair.GetType();
            WriteProperty(
                type.GetProperty(nameof(KeyValuePair<,>.Key))!.GetValue(pair)!,
                type.GetProperty(nameof(KeyValuePair<,>.Value))!.GetValue(pair),
                valueType);
        }

        _jsonWriter.WriteEndObject();
    }

    private void WriteProperty(object key, object? value, Type? declaredType)
    {
        WriteName(key);
        Write(value, declaredType);
    }

    private void WriteOther(object value, Type type)
    {
        ThrowIfNotJson(value);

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
            WriteProperty(property.Name, property.GetValue(value), IgnoreTypeOfDotNet(property.PropertyType));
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

    private static void ThrowIfNotJson(object value)
    {
        string? problem = value switch
        {
            Delegate => FunctionProblem,
            Exception => "an exception, which cannot be written as JSON. Throw it, or return its message.",
            ITuple => "a tuple, whose names are lost in JSON. Use new { ... } instead.",
            _ when IsTask(value.GetType()) =>
                "a task, which cannot be written as JSON. Return the task's value instead.",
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
            Enum => JsonSerializer.SerializeToNode(key, type, JsonOptions.EnumNames)!.ToString(),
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

    private static Type? FindItemType(Type sequenceType)
    {
        return IgnoreTypeOfDotNet(FindEnumerated(sequenceType));
    }

    // A generic dictionary is a sequence of KeyValuePair<TKey, TValue>.
    private static Type? FindValueType(Type dictionaryType)
    {
        Type? pairType = FindEnumerated(dictionaryType);

        return pairType is not null && IsGeneric(pairType, typeof(KeyValuePair<,>))
            ? IgnoreTypeOfDotNet(pairType.GetGenericArguments()[1])
            : null;
    }

    private static Type? FindEnumerated(Type type)
    {
        Type? contract = IsGeneric(type, typeof(IEnumerable<>))
            ? type
            : Array.Find(type.GetInterfaces(), candidate => IsGeneric(candidate, typeof(IEnumerable<>)));

        return contract?.GetGenericArguments()[0];
    }

    // System.Text.Json writes {} for a value that is declared as a type of the core library, such as IComparable or
    // ValueType. Null means that the value is written by its own class.
    private static Type? IgnoreTypeOfDotNet(Type? declaredType)
    {
        return declaredType?.Assembly == typeof(object).Assembly && !declaredType.IsAssignableTo(typeof(IEnumerable))
            ? null
            : declaredType;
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
