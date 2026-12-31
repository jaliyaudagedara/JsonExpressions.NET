using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// Converts an expression's result to a <see cref="JsonNode"/>, within
/// <see cref="CSharpExpressionLanguageOptions.MaxResultLength"/>.
/// </summary>
internal sealed class ResultSerializer
{
    // The depth Core allows for a document.
    public const int MaxDepth = 64;

    private static readonly JsonWriterOptions _writerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        MaxDepth = MaxDepth,
    };

    private static readonly JsonDocumentOptions _documentOptions = new()
    {
        AllowDuplicateProperties = false,
        MaxDepth = MaxDepth,
    };

    private readonly int _maxLength;

    public ResultSerializer(int maxLength)
    {
        _maxLength = maxLength;
    }

    public JsonNode? Serialize(object? value, CancellationToken cancellationToken)
    {
        if (value is Delegate)
        {
            throw new InvalidOperationException($"The result is {ResultWriter.FunctionProblem}");
        }

        LengthLimitedBuffer buffer = new(_maxLength, cancellationToken);
        using Utf8JsonWriter jsonWriter = new(buffer, _writerOptions);
        new ResultWriter(jsonWriter, buffer).Write(value);

        return JsonNode.Parse(buffer.WrittenSpan, documentOptions: _documentOptions);
    }
}
