using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET;

/// <summary>
/// Goes through one document within its time limit, and builds a new one.
/// </summary>
internal abstract class DocumentWalk
{
    private readonly DocumentDeadline _deadline;

    // Only there when the caller gave the document as valid JSON text.
    private readonly StringsAsWritten? _stringsAsWritten;

    private int _stringCount;

    protected DocumentWalk(
        IExpressionLanguage language,
        DocumentDeadline deadline,
        StringsAsWritten? stringsAsWritten)
    {
        Language = language;
        _deadline = deadline;
        _stringsAsWritten = stringsAsWritten;
    }

    protected IExpressionLanguage Language { get; }

    protected WalkPath Path { get; } = new();

    public JsonNode? Walk(JsonNode? node)
    {
        if (Path.Depth == JsonLimits.MaxDepth && node is JsonObject or JsonArray)
        {
            throw CreateInvalidValueException($"is nested more than {JsonLimits.MaxDepth} levels deep.");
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
            IReadOnlyList<StringValueSegment>? segments = _stringsAsWritten is null
                ? null
                : StringValueParser.ParseAsLanguageReads(value, Language)
                    ?? ParseAsWritten(_stringsAsWritten, stringIndex);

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
            output = run(_deadline.Token);
        }
        catch (OperationCanceledException exception) when (_deadline.CallerToken.IsCancellationRequested)
        {
            // The language saw the linked timeout token, whose source is disposed once the walk ends.
            throw new OperationCanceledException(exception.Message, exception, _deadline.CallerToken);
        }
        catch (OperationCanceledException) when (_deadline.Token.IsCancellationRequested)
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
        _deadline.CallerToken.ThrowIfCancellationRequested();

        if (_deadline.IsPassed)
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
        string message = $"The document did not finish within {_deadline.Timeout}.";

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
    // result. So the string is read as it is written, between its own quotes, if every marker then has an end.
    private IReadOnlyList<StringValueSegment>? ParseAsWritten(StringsAsWritten stringsAsWritten, int stringIndex)
    {
        string json = $"\"{stringsAsWritten.Read(stringIndex)}\"";
        JsonRewrite asWritten = new(json);

        if (MarkersAsWritten.Read(json, Language, asWritten) >= 0)
        {
            return null;
        }

        // The string again, with the code written as JSON.
        string value = JsonNode.Parse(asWritten.GetText())!.GetValue<string>();

        return StringValueParser.ParseAsLanguageReads(value, Language);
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
