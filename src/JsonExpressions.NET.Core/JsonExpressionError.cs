namespace JsonExpressions.NET;

/// <summary>
/// A mistake in an expression, found without running it.
/// </summary>
public sealed class JsonExpressionError
{
    internal JsonExpressionError(JsonExpressionException exception)
    {
        Message = exception.Message;
        Path = exception.Path;
        Expression = exception.Expression;
        Language = exception.Language;
        Exception = exception.InnerException;
    }

    /// <summary>
    /// Gets the message. <see cref="Exception"/> has the cause.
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
    /// Gets what the language threw, or <see langword="null"/> if a marker is not closed or is empty.
    /// </summary>
    public Exception? Exception { get; }
}
