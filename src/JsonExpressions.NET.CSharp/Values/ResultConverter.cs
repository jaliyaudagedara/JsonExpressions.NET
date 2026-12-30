using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// Applies the rules of <see cref="ResultWriter"/> inside an app's own class: to a value declared as
/// <see cref="object"/>, which can hold anything an expression makes, to JSON data, and to tuples and tasks.
/// </summary>
/// <remarks>
/// A <see cref="JsonNumberHandlingAttribute"/> has no effect on a value declared as <see cref="object"/>, because a
/// converter cannot see it. Such a value is also written without the type discriminator that a
/// <see cref="JsonDerivedTypeAttribute"/> on its base class gives it elsewhere.
/// </remarks>
internal sealed class ResultConverter : JsonConverter<object>
{
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert == typeof(object)
            || typeToConvert == typeof(JsonExpressionValue)
            || typeToConvert.IsAssignableTo(typeof(JsonNode))
            || ResultWriter.IsTupleOrTask(typeToConvert);
    }

    public override object Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException();
    }

    public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        new ResultWriter(writer).WriteInsideClass(value);
    }

    public override void WriteAsPropertyName(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        new ResultWriter(writer).WriteName(value);
    }
}
