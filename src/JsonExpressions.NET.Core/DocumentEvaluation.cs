using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Runs each expression of one document and builds the result.
/// </summary>
internal sealed class DocumentEvaluation : DocumentWalk
{
    private readonly int _maxOutputLength;

    private readonly ExpressionContext _expressionContext;

    private long _outputLength;

    public DocumentEvaluation(
        IExpressionLanguage language,
        TimeSpan timeout,
        int maxOutputLength,
        TimeProvider timeProvider,
        TypedStrings? typedStrings,
        ExpressionContext context,
        CancellationToken callerToken,
        CancellationToken evaluationToken)
        : base(language, timeout, timeProvider, typedStrings, callerToken, evaluationToken)
    {
        _maxOutputLength = maxOutputLength;
        _expressionContext = context;
    }

    protected override JsonNode? VisitMarkers(string value, int stringIndex)
    {
        IReadOnlyList<StringValueSegment> segments = Parse(value, stringIndex);

        if (segments is [{ IsExpression: true } wholeValue])
        {
            return EvaluateExpression(wholeValue.Text, ToValue);
        }

        StringBuilder text = new();
        foreach (StringValueSegment segment in segments)
        {
            text.Append(segment.IsExpression ? EvaluateExpression(segment.Text, ToText) : segment.Text);
        }

        return JsonValue.Create(text.ToString());
    }

    private T EvaluateExpression<T>(string expression, Func<JsonNode?, (T Value, int Length)> convert)
    {
        (T Value, int Length) output = Run(
            expression,
            token => convert(Language.Evaluate(expression, _expressionContext, token)));
        _outputLength += output.Length;

        if (_outputLength > _maxOutputLength)
        {
            throw CreateOutputTooLongException(expression);
        }

        return output.Value;
    }

    private JsonExpressionException CreateOutputTooLongException(string expression)
    {
        string path = Path.ToString();

        return new JsonExpressionException(
            $"The document's expressions produced more than {_maxOutputLength} characters, the "
            + $"MaxOutputLength limit. It stopped at the '{Language.Name}' expression at '{path}'.",
            path,
            expression,
            Language.Name,
            new InvalidOperationException($"The output is longer than the limit of {_maxOutputLength} characters."));
    }

    // A result from another tree or from a variable is copied: moving it would change the app's data.
    private (JsonNode? Value, int Length) ToValue(JsonNode? result)
    {
        if (result is null)
        {
            return (null, "null".Length);
        }

        // Before DeepClone, which recurses without a limit: writing stops at 64 levels.
        int length = Encoding.UTF8.GetCharCount(JsonText.Write(result, Path.Depth));
        bool isShared = result.Parent is not null
            || _expressionContext.Variables.Values.Contains(result, ReferenceEqualityComparer.Instance);

        return (isShared ? result.DeepClone() : result, length);
    }

    private static (string Value, int Length) ToText(JsonNode? result)
    {
        string text = result switch
        {
            null => string.Empty,
            JsonValue value when value.TryGetValue(out string? stringValue) => stringValue,
            JsonValue value when value.GetValueKind() == JsonValueKind.String => DecodeJsonString(value),
            _ => Encoding.UTF8.GetString(JsonText.Write(result)),
        };

        return (text, text.Length);
    }

    // A string that wraps a .NET type, such as a DateTime, is read back from its JSON, so it has no quotes.
    private static string DecodeJsonString(JsonValue value)
    {
        Utf8JsonReader jsonReader = new(JsonText.Write(value));
        jsonReader.Read();

        return jsonReader.GetString() ?? string.Empty;
    }
}
