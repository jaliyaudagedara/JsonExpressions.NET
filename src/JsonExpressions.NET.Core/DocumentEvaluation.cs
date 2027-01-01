using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET;

/// <summary>
/// Goes through one document within the time limit of the evaluation, runs each expression and builds the result.
/// </summary>
internal sealed class DocumentEvaluation
{
    private readonly IExpressionLanguage _language;

    private readonly EvaluationDeadline _evaluationDeadline;

    private readonly StringValueReader _stringValueReader;

    private readonly ExpressionContext _expressionContext;

    private readonly int _maxOutputLength;

    private readonly DocumentPath _documentPath = new();

    private long _outputLength;

    public DocumentEvaluation(
        IExpressionLanguage language,
        EvaluationDeadline evaluationDeadline,
        StringValueReader stringValueReader,
        ExpressionContext expressionContext,
        int maxOutputLength)
    {
        _language = language;
        _evaluationDeadline = evaluationDeadline;
        _stringValueReader = stringValueReader;
        _expressionContext = expressionContext;
        _maxOutputLength = maxOutputLength;
    }

    public JsonNode? EvaluateNode(JsonNode? node)
    {
        if (_documentPath.Depth == JsonLimits.MaxDepth && node is JsonObject or JsonArray)
        {
            throw CreateInvalidValueException($"is nested more than {JsonLimits.MaxDepth} levels deep.");
        }

        return node switch
        {
            null => null,
            JsonObject jsonObject => EvaluateObject(jsonObject),
            JsonArray jsonArray => EvaluateArray(jsonArray),
            JsonValue jsonValue when TryGetString(jsonValue, out string? value)
                => EvaluateString(jsonValue, value),
            JsonValue jsonValue when jsonValue.GetValueKind() is JsonValueKind.Object or JsonValueKind.Array
                => throw CreateInvalidValueException(
                    "wraps a .NET object that is written as a JSON object or array, so markers in it cannot be "
                    + "evaluated. Build it with JsonSerializer.SerializeToNode instead."),
            _ => node.DeepClone(),
        };
    }

    private JsonObject EvaluateObject(JsonObject source)
    {
        _evaluationDeadline.ThrowIfPassed();
        JsonObject result = new(source.Options);
        using IEnumerator<KeyValuePair<string, JsonNode?>> properties = ReadProperties(source);
        while (properties.MoveNext())
        {
            (string name, JsonNode? value) = properties.Current;
            _documentPath.Enter(name);
            result.Add(name, EvaluateNode(value));
            _documentPath.Leave();
        }

        return result;
    }

    private JsonArray EvaluateArray(JsonArray source)
    {
        _evaluationDeadline.ThrowIfPassed();
        JsonArray result = new(source.Options);
        foreach (JsonNode? item in source)
        {
            _documentPath.Enter(result.Count);
            result.Add(EvaluateNode(item));
            _documentPath.Leave();
        }

        return result;
    }

    private JsonNode? EvaluateString(JsonValue jsonValue, string value)
    {
        IReadOnlyList<StringValueSegment>? segments = ReadSegments(value);

        if (segments is null)
        {
            return jsonValue.DeepClone();
        }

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
        (T Value, int Length) output;
        try
        {
            _evaluationDeadline.ThrowIfPassed();
            output = convert(_language.Evaluate(expression, _expressionContext, _evaluationDeadline.Token));

            // A language can ignore the token, and an evaluation must not succeed after its time is over.
            _evaluationDeadline.ThrowIfPassed();
        }
        catch (Exception exception)
        {
            throw CreateFailure(expression, exception);
        }

        _outputLength += output.Length;

        if (_outputLength > _maxOutputLength)
        {
            throw CreateOutputTooLongException(expression);
        }

        return output.Value;
    }

    // A cancellation and a timeout come before what the language threw, because it can have thrown that for them.
    private Exception CreateFailure(string expression, Exception exception)
    {
        bool isPassed = _evaluationDeadline.IsPassed;

        if (_evaluationDeadline.CallerToken.IsCancellationRequested)
        {
            // With the token of the caller: the language has another one, whose source is disposed once the evaluation
            // ends.
            return new OperationCanceledException(
                "The expression was cancelled.",
                exception,
                _evaluationDeadline.CallerToken);
        }

        return isPassed ? CreateTimeoutException(expression) : CreateLanguageException(expression, exception);
    }

    private JsonExpressionException CreateLanguageException(string expression, Exception exception)
    {
        string path = _documentPath.ToString();

        return new JsonExpressionException(
            $"The expression at '{path}' failed in the '{_language.Name}' language. See the inner exception for "
            + "the cause.",
            path,
            expression,
            _language.Name,
            exception);
    }

    private JsonExpressionException CreateTimeoutException(string expression)
    {
        string path = _documentPath.ToString();
        TimeoutException cause = _evaluationDeadline.CreateTimeoutException();

        return new JsonExpressionException(
            $"{cause.Message} It stopped at the '{_language.Name}' expression at '{path}'.",
            path,
            expression,
            _language.Name,
            cause);
    }

    private JsonExpressionException CreateOutputTooLongException(string expression)
    {
        string path = _documentPath.ToString();

        return new JsonExpressionException(
            $"The expressions produced more than {_maxOutputLength} characters, the "
            + $"MaxOutputLength limit. It stopped at the '{_language.Name}' expression at '{path}'.",
            path,
            expression,
            _language.Name,
            new InvalidOperationException($"The output is longer than the limit of {_maxOutputLength} characters."));
    }

    private JsonException CreateInvalidValueException(string problem, Exception? innerException = null)
    {
        string path = _documentPath.ToString();

        return new JsonException(
            $"The value at '{path}' {problem}",
            path,
            lineNumber: null,
            bytePositionInLine: null,
            innerException);
    }

    // Gives null for a value without a marker.
    private IReadOnlyList<StringValueSegment>? ReadSegments(string value)
    {
        try
        {
            return _stringValueReader.Read(value);
        }
        catch (InvalidMarkerException exception)
        {
            string path = _documentPath.ToString();

            throw new JsonExpressionException(
                $"The value at '{path}' has invalid expression syntax. {exception.Message}",
                path,
                value,
                language: null,
                innerException: null);
        }
        catch (Exception exception)
        {
            throw CreateFailure(value, exception);
        }
    }

    // A parsed string is decoded on its first read, so an undecodable one surfaces only here.
    private bool TryGetString(JsonValue jsonValue, [NotNullWhen(true)] out string? value)
    {
        try
        {
            return jsonValue.TryGetValue(out value);
        }
        catch (InvalidOperationException exception)
        {
            throw JsonText.CreateNotDecodableException("The string", _documentPath.ToString(), exception);
        }
    }

    // A parsed object decodes all its property names, and finds those that are there twice, on first access.
    private IEnumerator<KeyValuePair<string, JsonNode?>> ReadProperties(JsonObject jsonObject)
    {
        try
        {
            return jsonObject.GetEnumerator();
        }
        catch (InvalidOperationException exception)
        {
            throw JsonText.CreateNotDecodableException(
                "A property name in the object",
                _documentPath.ToString(),
                exception);
        }
        catch (ArgumentException exception)
        {
            throw CreateInvalidValueException("has the same property name twice.", exception);
        }
    }

    // A result from another tree or from a variable is copied: moving it would change the app's data.
    private (JsonNode? Value, int Length) ToValue(JsonNode? result)
    {
        if (result is null)
        {
            return (null, "null".Length);
        }

        // Before DeepClone, which recurses without a limit: writing stops at 64 levels.
        int length = Encoding.UTF8.GetCharCount(JsonText.Write(result, _documentPath.Depth));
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
