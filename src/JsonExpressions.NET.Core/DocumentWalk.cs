using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Goes through one document within its time limit, and builds a new one.
/// </summary>
internal abstract class DocumentWalk
{
    private readonly TimeSpan _timeout;

    private readonly TimeProvider _timeProvider;

    // The strings of the JSON text, when the document is valid JSON text that the caller gave.
    private readonly TypedStrings? _typedStrings;

    private readonly CancellationToken _callerToken;

    private readonly CancellationToken _walkToken;

    private readonly long _startTimestamp;

    private int _stringCount;

    protected DocumentWalk(
        IExpressionLanguage language,
        TimeSpan timeout,
        TimeProvider timeProvider,
        TypedStrings? typedStrings,
        CancellationToken callerToken,
        CancellationToken walkToken)
    {
        Language = language;
        _timeout = timeout;
        _timeProvider = timeProvider;
        _typedStrings = typedStrings;
        _callerToken = callerToken;
        _walkToken = walkToken;
        _startTimestamp = timeProvider.GetTimestamp();
    }

    protected IExpressionLanguage Language { get; }

    protected WalkPath Path { get; } = new();

    public JsonNode? Walk(JsonNode? node)
    {
        if (Path.Depth == JsonText.MaxDepth && node is JsonObject or JsonArray)
        {
            throw CreateInvalidValueException($"is nested more than {JsonText.MaxDepth} levels deep.");
        }

        return node switch
        {
            null => null,
            JsonObject jsonObject => WalkObject(jsonObject),
            JsonArray jsonArray => WalkArray(jsonArray),
            JsonValue jsonValue when TryGetString(jsonValue, out string? value)
                => WalkString(jsonValue, value),
            JsonValue jsonValue when jsonValue.GetValueKind() is JsonValueKind.Object or JsonValueKind.Array
                => throw CreateInvalidValueException(
                    "wraps a .NET object that is written as a JSON object or array, so markers in it cannot be "
                    + "evaluated. Build it with JsonSerializer.SerializeToNode instead."),
            _ => node.DeepClone(),
        };
    }

    /// <summary>
    /// Gives what a string with markers becomes in the new document.
    /// </summary>
    protected abstract JsonNode? VisitMarkers(string value, int stringIndex);

    protected IReadOnlyList<StringValueSegment> Parse(string value, int stringIndex)
    {
        try
        {
            IReadOnlyList<StringValueSegment>? segments = _typedStrings is null
                ? null
                : StringValueParser.ParseAsLanguageReads(value, Language)
                    ?? ParseAsTyped(_typedStrings, stringIndex);

            return segments ?? StringValueParser.Parse(value, Language);
        }
        catch (InvalidMarkerException exception)
        {
            string path = Path.ToString();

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

    /// <summary>
    /// Runs one step of the language, and says where it failed.
    /// </summary>
    protected T Run<T>(string expression, Func<CancellationToken, T> run)
    {
        ThrowIfCanceledOrPastDeadline(expression);

        T output;
        try
        {
            output = run(_walkToken);
        }
        catch (OperationCanceledException exception) when (_callerToken.IsCancellationRequested)
        {
            // The language saw the linked timeout token, whose source is disposed once the walk ends.
            throw new OperationCanceledException(exception.Message, exception, _callerToken);
        }
        catch (OperationCanceledException) when (_walkToken.IsCancellationRequested)
        {
            throw CreateTimeoutException(expression);
        }
        catch (Exception exception)
        {
            throw CreateLanguageException(expression, exception);
        }

        // A language can ignore the token, and a document must not succeed after its time is over.
        ThrowIfCanceledOrPastDeadline(expression);

        return output;
    }

    protected void ThrowIfCanceledOrPastDeadline(string expression)
    {
        _callerToken.ThrowIfCancellationRequested();

        if (_walkToken.IsCancellationRequested || IsPastDeadline())
        {
            throw CreateTimeoutException(expression);
        }
    }

    private JsonObject WalkObject(JsonObject source)
    {
        JsonObject result = new(source.Options);
        using IEnumerator<KeyValuePair<string, JsonNode?>> properties = ReadProperties(source);
        while (properties.MoveNext())
        {
            (string name, JsonNode? value) = properties.Current;
            Path.Enter(name);
            result.Add(name, Walk(value));
            Path.Leave();
        }

        return result;
    }

    private JsonArray WalkArray(JsonArray source)
    {
        JsonArray result = new(source.Options);
        foreach (JsonNode? item in source)
        {
            Path.Enter(result.Count);
            result.Add(Walk(item));
            Path.Leave();
        }

        return result;
    }

    private JsonNode? WalkString(JsonValue node, string value)
    {
        int stringIndex = _stringCount++;

        return JsonExpressionEvaluator.ContainsExpression(value) ? VisitMarkers(value, stringIndex) : node.DeepClone();
    }

    // The token's timer runs on the thread pool, so it fires late when the pool is starved.
    private bool IsPastDeadline()
    {
        return _timeout != Timeout.InfiniteTimeSpan
            && _timeProvider.GetElapsedTime(_startTimestamp) >= _timeout;
    }

    private JsonExpressionException CreateLanguageException(string expression, Exception exception)
    {
        string path = Path.ToString();

        return new JsonExpressionException(
            $"The expression at '{path}' failed in the '{Language.Name}' language.",
            path,
            expression,
            Language.Name,
            exception);
    }

    private JsonExpressionException CreateTimeoutException(string expression)
    {
        string path = Path.ToString();
        string message = $"The document did not finish evaluating within {_timeout}.";

        return new JsonExpressionException(
            $"{message} It stopped at the '{Language.Name}' expression at '{path}'.",
            path,
            expression,
            Language.Name,
            new TimeoutException(message));
    }

    private JsonException CreateInvalidValueException(string problem)
    {
        string path = Path.ToString();

        return new JsonException(
            $"The value at '{path}' {problem}",
            path,
            lineNumber: null,
            bytePositionInLine: null);
    }

    // JSON has read the backslashes of the code, for example \n as a line break, and the language cannot read the
    // result. So the string is read as it is typed, between its own quotes, if every marker then has an end.
    private IReadOnlyList<StringValueSegment>? ParseAsTyped(TypedStrings typedStrings, int stringIndex)
    {
        string json = $"\"{typedStrings.Read(stringIndex)}\"";
        JsonRewrite asWritten = new(json);

        if (MarkersAsWritten.Read(json, Language, asWritten) >= 0)
        {
            return null;
        }

        // The text is the string again, with the code written as JSON.
        return StringValueParser.ParseAsLanguageReads(JsonNode.Parse(asWritten.Text)!.GetValue<string>(), Language);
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
            throw JsonText.CreateNotDecodableException("The string", Path.ToString(), exception);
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
            throw JsonText.CreateNotDecodableException("A property name in the object", Path.ToString(), exception);
        }
    }
}
