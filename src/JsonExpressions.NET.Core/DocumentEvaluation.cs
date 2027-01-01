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

    // Only there when the caller gave the document as valid JSON text.
    private readonly StringsAsWritten? _stringsAsWritten;

    private readonly ExpressionContext _expressionContext;

    private readonly int _maxOutputLength;

    private readonly DocumentPath _documentPath = new();

    private long _outputLength;

    private int _stringCount;

    public DocumentEvaluation(
        IExpressionLanguage language,
        EvaluationDeadline evaluationDeadline,
        StringsAsWritten? stringsAsWritten,
        ExpressionContext expressionContext,
        int maxOutputLength)
    {
        _language = language;
        _evaluationDeadline = evaluationDeadline;
        _stringsAsWritten = stringsAsWritten;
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
        int stringIndex = _stringCount++;

        if (!JsonExpressionEvaluator.ContainsExpression(value))
        {
            return jsonValue.DeepClone();
        }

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
        ThrowIfCanceledOrPastDeadline(expression);

        (T Value, int Length) output;
        try
        {
            output = convert(_language.Evaluate(expression, _expressionContext, _evaluationDeadline.Token));
        }
        catch (Exception exception)
        {
            bool isPassed = _evaluationDeadline.IsPassed;

            if (_evaluationDeadline.CallerToken.IsCancellationRequested)
            {
                // With the token of the caller: the language has another one, whose source is disposed once the
                // evaluation ends.
                throw new OperationCanceledException(
                    "The expression was cancelled.",
                    exception,
                    _evaluationDeadline.CallerToken);
            }

            throw isPassed ? CreateTimeoutException(expression) : CreateLanguageException(expression, exception);
        }

        // A language can ignore the token, and an evaluation must not succeed after its time is over.
        ThrowIfCanceledOrPastDeadline(expression);

        _outputLength += output.Length;

        if (_outputLength > _maxOutputLength)
        {
            throw CreateOutputTooLongException(expression);
        }

        return output.Value;
    }

    private void ThrowIfCanceledOrPastDeadline(string expression)
    {
        bool isPassed = _evaluationDeadline.IsPassed;
        _evaluationDeadline.CallerToken.ThrowIfCancellationRequested();

        if (isPassed)
        {
            throw CreateTimeoutException(expression);
        }
    }

    private JsonExpressionException CreateLanguageException(string expression, Exception exception)
    {
        string path = _documentPath.ToString();

        return new JsonExpressionException(
            $"The expression at '{path}' failed in the '{_language.Name}' language.",
            path,
            expression,
            _language.Name,
            exception);
    }

    private JsonExpressionException CreateTimeoutException(string expression)
    {
        string path = _documentPath.ToString();
        string message = $"The evaluation did not finish within {_evaluationDeadline.Timeout}.";

        return new JsonExpressionException(
            $"{message} It stopped at the '{_language.Name}' expression at '{path}'.",
            path,
            expression,
            _language.Name,
            new TimeoutException(message));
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

    private IReadOnlyList<StringValueSegment> Parse(string value, int stringIndex)
    {
        try
        {
            IReadOnlyList<StringValueSegment>? segments = _stringsAsWritten is null
                ? null
                : ParseJsonString(_stringsAsWritten, value, stringIndex);

            return segments ?? StringValueParser.Parse(value, _language);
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
            throw CreateLanguageException(value, exception);
        }
    }

    private IReadOnlyList<StringValueSegment>? ParseJsonString(
        StringsAsWritten stringsAsWritten,
        string value,
        int stringIndex)
    {
        IReadOnlyList<StringValueSegment>? segments = stringsAsWritten.HasTypedSlashes(stringIndex, value)
            ? null
            : StringValueParser.ParseAsLanguageReads(value, _language);

        return segments ?? ParseAsWritten(stringsAsWritten, stringIndex);
    }

    // JSON has read the backslashes of the code, for example \n as a line break, and that is not the code that was
    // typed. So each marker is read by itself, as JSON or as it is written, if every marker then has an end.
    private IReadOnlyList<StringValueSegment>? ParseAsWritten(StringsAsWritten stringsAsWritten, int stringIndex)
    {
        string json = $"\"{stringsAsWritten.Read(stringIndex)}\"";
        JsonRewrite jsonRewrite = new(json);

        if (MarkersAsWritten.Read(json, _language, jsonRewrite) >= 0)
        {
            return null;
        }

        // The string again, with the code written as JSON.
        string value = JsonNode.Parse(jsonRewrite.GetText())!.GetValue<string>();

        return StringValueParser.ParseAsLanguageReads(value, _language);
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
