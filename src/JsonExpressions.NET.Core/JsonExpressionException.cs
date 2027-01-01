using System.Diagnostics.CodeAnalysis;

namespace JsonExpressions.NET;

/// <summary>
/// An expression failed, or an evaluation passed a limit. <see cref="Exception.InnerException"/> has the cause.
/// </summary>
/// <remarks>
/// The inner exception can contain values of variables. The message of this exception does not.
/// </remarks>
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Only the evaluator constructs the type, always with a path and an expression.")]
public sealed class JsonExpressionException : Exception
{
    // Do not put the value of a variable in the message.
    internal JsonExpressionException(
        string message,
        string path,
        string expression,
        string? language,
        Exception? innerException)
        : base(message, innerException)
    {
        Path = path;
        Expression = expression;
        Language = language;
    }

    /// <summary>
    /// Gets the JSON path of the string with the expression, such as <c>$.items[2].price</c>. It has the format of
    /// <see cref="System.Text.Json.Nodes.JsonNode.GetPath"/>.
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
}
