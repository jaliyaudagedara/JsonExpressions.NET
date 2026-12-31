using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Goes through one document, runs each expression and builds the result.
/// </summary>
internal sealed class DocumentEvaluation
{
    private readonly IExpressionLanguage _language;

    private readonly TimeSpan _timeout;

    private readonly int _maxOutputLength;

    private readonly TimeProvider _timeProvider;

    // The strings of the JSON text, when the document is valid JSON text that the caller gave.
    private readonly TypedStrings? _typedStrings;

    private readonly ExpressionContext _expressionContext;

    private readonly CancellationToken _callerToken;

    private readonly CancellationToken _evaluationToken;

    private readonly WalkPath _path = new();

    private readonly long _startTimestamp;

    private long _outputLength;

    private int _stringCount;

    public DocumentEvaluation(
        IExpressionLanguage language,
        TimeSpan timeout,
        int maxOutputLength,
        TimeProvider timeProvider,
        TypedStrings? typedStrings,
        ExpressionContext context,
        CancellationToken callerToken,
        CancellationToken evaluationToken)
    {
        _language = language;
        _timeout = timeout;
        _maxOutputLength = maxOutputLength;
        _timeProvider = timeProvider;
        _typedStrings = typedStrings;
        _expressionContext = context;
        _callerToken = callerToken;
        _evaluationToken = evaluationToken;
        _startTimestamp = timeProvider.GetTimestamp();
    }

    public JsonNode? EvaluateNode(JsonNode? node)
    {
        if (_path.Depth == JsonText.MaxDepth && node is JsonObject or JsonArray)
        {
            throw CreateInvalidValueException($"is nested more than {JsonText.MaxDepth} levels deep.");
        }

        return node switch
        {
            null => null,
            JsonObject jsonObject => EvaluateObject(jsonObject),
            JsonArray jsonArray => EvaluateArray(jsonArray),
            JsonValue jsonValue when TryGetString(jsonValue, out string? value)
                => EvaluateStringValue(jsonValue, value),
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
            _path.Enter(name);
            result.Add(name, EvaluateNode(value));
            _path.Leave();
        }

        return result;
    }

    private JsonArray EvaluateArray(JsonArray source)
    {
        JsonArray result = new(source.Options);
        foreach (JsonNode? item in source)
        {
            _path.Enter(result.Count);
            result.Add(EvaluateNode(item));
            _path.Leave();
        }

        return result;
    }

    private JsonNode? EvaluateStringValue(JsonValue node, string value)
    {
        int stringIndex = _stringCount++;

        if (!JsonExpressionEvaluator.ContainsExpression(value))
        {
            return node.DeepClone();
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
            JsonNode? result = _language.Evaluate(expression, _expressionContext, _evaluationToken);
            output = convert(result);
        }
        catch (OperationCanceledException exception) when (_callerToken.IsCancellationRequested)
        {
            // The language saw the linked timeout token, whose source is disposed once the evaluation ends.
            throw new OperationCanceledException(exception.Message, exception, _callerToken);
        }
        catch (OperationCanceledException) when (_evaluationToken.IsCancellationRequested)
        {
            throw CreateTimeoutException(expression);
        }
        catch (Exception exception)
        {
            throw CreateLanguageException(expression, exception);
        }

        // A language can ignore the token, and a document must not succeed after its time is over.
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
        _callerToken.ThrowIfCancellationRequested();

        if (_evaluationToken.IsCancellationRequested || IsPastDeadline())
        {
            throw CreateTimeoutException(expression);
        }
    }

    // The token's timer runs on the thread pool, so it fires late when the pool is starved.
    private bool IsPastDeadline()
    {
        return _timeout != Timeout.InfiniteTimeSpan
            && _timeProvider.GetElapsedTime(_startTimestamp) >= _timeout;
    }

    private JsonExpressionException CreateLanguageException(string expression, Exception exception)
    {
        string path = _path.ToString();

        return new JsonExpressionException(
            $"The expression at '{path}' failed in the '{_language.Name}' language.",
            path,
            expression,
            _language.Name,
            exception);
    }

    private JsonExpressionException CreateTimeoutException(string expression)
    {
        string path = _path.ToString();
        string message = $"The document did not finish evaluating within {_timeout}.";

        return new JsonExpressionException(
            $"{message} It stopped at the '{_language.Name}' expression at '{path}'.",
            path,
            expression,
            _language.Name,
            new TimeoutException(message));
    }

    private JsonExpressionException CreateOutputTooLongException(string expression)
    {
        string path = _path.ToString();

        return new JsonExpressionException(
            $"The document's expressions produced more than {_maxOutputLength} characters, the "
            + $"MaxOutputLength limit. It stopped at the '{_language.Name}' expression at '{path}'.",
            path,
            expression,
            _language.Name,
            new InvalidOperationException($"The output is longer than the limit of {_maxOutputLength} characters."));
    }

    private JsonException CreateInvalidValueException(string problem)
    {
        string path = _path.ToString();

        return new JsonException(
            $"The value at '{path}' {problem}",
            path,
            lineNumber: null,
            bytePositionInLine: null);
    }

    private IReadOnlyList<StringValueSegment> Parse(string value, int stringIndex)
    {
        try
        {
            IReadOnlyList<StringValueSegment>? segments = _typedStrings is null
                ? null
                : StringValueParser.ParseAsLanguageReads(value, _language)
                    ?? ParseAsTyped(_typedStrings, stringIndex);

            return segments ?? StringValueParser.Parse(value, _language);
        }
        catch (InvalidMarkerException exception)
        {
            string path = _path.ToString();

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

    // JSON has read the backslashes of the code, for example \n as a line break, and the language cannot read the
    // result. So the string is read as it is typed, between its own quotes, if every marker then has an end.
    private IReadOnlyList<StringValueSegment>? ParseAsTyped(TypedStrings typedStrings, int stringIndex)
    {
        string json = $"\"{typedStrings.Read(stringIndex)}\"";
        JsonRewrite asWritten = new(json);

        if (MarkersAsWritten.Read(json, _language, asWritten) >= 0)
        {
            return null;
        }

        // The text is the string again, with the code written as JSON.
        return StringValueParser.ParseAsLanguageReads(JsonNode.Parse(asWritten.Text)!.GetValue<string>(), _language);
    }

    // A parsed string is decoded on its first read, so an undecodable one surfaces only here.
    private bool TryGetString(JsonValue node, [NotNullWhen(true)] out string? value)
    {
        try
        {
            return node.TryGetValue(out value);
        }
        catch (InvalidOperationException exception)
        {
            throw JsonText.CreateNotDecodableException("The string", _path.ToString(), exception);
        }
    }

    // A parsed object decodes all its property names on first access.
    private IEnumerator<KeyValuePair<string, JsonNode?>> ReadProperties(JsonObject node)
    {
        try
        {
            return node.GetEnumerator();
        }
        catch (InvalidOperationException exception)
        {
            throw JsonText.CreateNotDecodableException("A property name in the object", _path.ToString(), exception);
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
        int length = Encoding.UTF8.GetCharCount(JsonText.Write(result, _path.Depth));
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
