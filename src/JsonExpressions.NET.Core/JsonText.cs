using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// The JSON text of a value, as interpolation inserts it.
/// </summary>
internal static class JsonText
{
    // The depth System.Text.Json parses to by default, so EvaluateJson and EvaluateNode accept the same
    // documents. The document they return is held to it too.
    public const int MaxDepth = 64;

    // Interpolated text is a string value, so it is escaped once when the result is written. Escaping it here as
    // well would put \u00E9 for é, or \u003C for <, into the text itself.
    private static readonly JsonWriterOptions _writerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // Writes as ToJsonString() does, but with relaxed escaping. JsonSerializerOptions would need a type resolver
    // for values that wrap CLR objects, and the default one is not AOT-safe. The depth is the number of objects and
    // arrays the node will be inside, which count towards MaxDepth.
    public static ReadOnlySpan<byte> Write(JsonNode node, int depth = 0)
    {
        int remainingDepth = MaxDepth - depth;

        // The writer reads a MaxDepth of 0 as its own default of 1,000.
        if (remainingDepth == 0 && node.GetValueKind() is JsonValueKind.Object or JsonValueKind.Array)
        {
            throw new InvalidOperationException($"The result is nested more than {MaxDepth} levels deep.");
        }

        ArrayBufferWriter<byte> buffer = new();
        using Utf8JsonWriter writer = new(buffer, _writerOptions with { MaxDepth = remainingDepth });
        node.WriteTo(writer);
        writer.Flush();

        return buffer.WrittenSpan;
    }
}
