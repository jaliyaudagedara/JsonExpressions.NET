using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// Applies the rules of <see cref="ResultWriter"/> inside an app's own class: to a value declared as
/// <see cref="object"/>, which can hold anything an expression makes, and to JSON data.
/// </summary>
/// <remarks>
/// A <see cref="JsonNumberHandlingAttribute"/> has no effect on a value declared as <see cref="object"/>, because a
/// converter cannot see it.
/// </remarks>
internal sealed class ResultConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert == typeof(object)
            || typeToConvert == typeof(JsonExpressionValue)
            || typeToConvert.IsAssignableTo(typeof(JsonNode));
    }

    // For the type itself: on .NET 11, a converter of object does not write keys of another type.
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        return (JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(typeToConvert))!;
    }

    private sealed class Converter<T> : JsonConverter<T>
        where T : notnull
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotSupportedException();
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            new ResultWriter(writer).WriteInsideClass(value);
        }

        public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            new ResultWriter(writer).WriteName(value);
        }
    }
}
