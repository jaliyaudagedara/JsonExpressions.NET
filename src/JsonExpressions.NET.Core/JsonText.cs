using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Reads and writes JSON text, and holds the depth limit of a document.
/// </summary>
internal static class JsonText
{
    // The default depth of System.Text.Json, so EvaluateJson and EvaluateNode accept and return the same documents.
    public const int MaxDepth = 64;

    // The text goes into a string value, which is escaped when it is written: a second escape here would stay in it.
    private static readonly JsonWriterOptions _writerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonDocumentOptions _documentOptions = new()
    {
        AllowDuplicateProperties = false,
    };

    /// <summary>
    /// Reads JSON text, and refuses an object that has the same property name twice.
    /// </summary>
    /// <exception cref="JsonException">The text is not valid JSON, or is nested too deep.</exception>
    public static JsonNode? Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json, documentOptions: _documentOptions);
        }
        catch (InvalidOperationException exception)
        {
            // The duplicate-name check decodes every property name, and gives no location for one that fails.
            throw CreateNotDecodableException("A property name in the JSON", path: null, exception);
        }
    }

    public static JsonException CreateNotDecodableException(
        string subject,
        string? path,
        InvalidOperationException exception)
    {
        string location = path is null ? string.Empty : $" at '{path}'";

        return new JsonException(
            $"{subject}{location} cannot be decoded, for example because it holds an unpaired surrogate.",
            path,
            lineNumber: null,
            bytePositionInLine: null,
            exception);
    }

    /// <summary>
    /// Writes a node as <c>ToJsonString()</c> does, but with relaxed escaping and without a type resolver, which is not
    /// AOT-safe.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="depth">The number of objects and arrays that the node will be inside.</param>
    public static ReadOnlySpan<byte> Write(JsonNode node, int depth = 0)
    {
        int remainingDepth = MaxDepth - depth;

        // The writer reads a MaxDepth of 0 as its own default of 1,000.
        if (remainingDepth == 0 && node.GetValueKind() is JsonValueKind.Object or JsonValueKind.Array)
        {
            throw new InvalidOperationException($"The result is nested more than {MaxDepth} levels deep.");
        }

        ArrayBufferWriter<byte> buffer = new();
        using Utf8JsonWriter jsonWriter = new(buffer, _writerOptions with { MaxDepth = remainingDepth });
        node.WriteTo(jsonWriter);
        jsonWriter.Flush();

        return buffer.WrittenSpan;
    }
}
