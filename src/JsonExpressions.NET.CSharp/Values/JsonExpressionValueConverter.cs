using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// Reads and writes a <see cref="JsonExpressionValue"/> as the JSON it holds, also inside an app's own class. Without
/// it, System.Text.Json would treat every <see cref="JsonExpressionValue"/> as a list.
/// </summary>
internal sealed class JsonExpressionValueConverter : JsonConverter<JsonExpressionValue>
{
    public override JsonExpressionValue? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        return JsonExpressionValue.FromNode(JsonNode.Parse(ref reader));
    }

    public override void Write(Utf8JsonWriter writer, JsonExpressionValue value, JsonSerializerOptions options)
    {
        value.Node.WriteTo(writer, options);
    }
}
