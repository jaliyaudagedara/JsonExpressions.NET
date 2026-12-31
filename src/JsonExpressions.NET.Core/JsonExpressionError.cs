using System.Text.Json.Serialization;

namespace JsonExpressions.NET;

/// <summary>
/// A mistake in an expression, found without running it.
/// </summary>
public sealed class JsonExpressionError
{
    internal JsonExpressionError(JsonExpressionException exception)
    {
        Message = exception.InnerException?.Message ?? exception.Message;
        Path = exception.Path;
        Expression = exception.Expression;
        Language = exception.Language;
        Exception = exception.InnerException;
    }

    /// <summary>
    /// Gets what is wrong: the message of the language, or why the marker can't be read.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Gets the JSON path of the string with the expression, such as <c>$.items[2].price</c>.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Gets the expression, or the whole string if a marker has no end or is empty.
    /// </summary>
    public string Expression { get; }

    /// <summary>
    /// Gets the name of the language, or <see langword="null"/> if a marker is not closed or is empty.
    /// </summary>
    public string? Language { get; }

    /// <summary>
    /// Gets what the language threw, or <see langword="null"/> if a marker is not closed or is empty. It is not
    /// written to JSON.
    /// </summary>
    [JsonIgnore]
    public Exception? Exception { get; }
}
