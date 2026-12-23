using System.Diagnostics.CodeAnalysis;

namespace JsonExpressions.NET;

/// <summary>
/// An expression in a document, or in one string value, could not be evaluated: its syntax is invalid, the language
/// failed, the evaluation timed out, or the output was too long.
/// </summary>
/// <remarks>
/// The message names the path and the language and never includes data values. The
/// <see cref="Exception.InnerException"/> comes from the language, and its message is controlled by whoever wrote
/// the expression, so it may contain data. A timeout has an inner <see cref="TimeoutException"/>, and going over
/// <see cref="JsonExpressionEvaluatorOptions.MaxOutputLength"/> an inner <see cref="InvalidOperationException"/>.
/// </remarks>
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Only the evaluator constructs the type, always with a path and an expression.")]
public sealed class JsonExpressionException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JsonExpressionException"/> class.
    /// </summary>
    /// <param name="message">The message. It must not include data values.</param>
    /// <param name="path">The JSON path of the string value that holds the expression.</param>
    /// <param name="expression">The expression text, or the whole string value for a syntax error.</param>
    /// <param name="language">The language name, or <see langword="null"/> for a syntax error.</param>
    /// <param name="innerException">The exception that caused this one, if any.</param>
    internal JsonExpressionException(
        string message,
        string path,
        string expression,
        string? language,
        Exception? innerException)
        : base(message, innerException)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(expression);

        Path = path;
        Expression = expression;
        Language = language;
    }

    /// <summary>
    /// Gets the JSON path of the string value that holds the expression, for example <c>$.items[2].price</c> or
    /// <c>$['first name'].x</c>.
    /// </summary>
    /// <remarks>
    /// The path starts at the node passed to the evaluator, also when that node is part of a larger tree. For
    /// <see cref="JsonExpressionEvaluator.EvaluateString"/> it is always <c>$</c>. Its format is that of
    /// <see cref="System.Text.Json.Nodes.JsonNode.GetPath"/> in .NET 10, on every runtime. It is not an RFC 9535
    /// Normalized Path. It can be ambiguous for a property name that contains a single quote, for an empty name, or
    /// for a name with control characters. For example, <c>it's</c> gives <c>$['it's']</c>, the empty name gives
    /// <c>$.</c>, and a name holding a line break gives a path holding the raw line break.
    /// </remarks>
    public string Path { get; }

    /// <summary>
    /// Gets the expression text. For a syntax error it is the whole string value, since no single expression could
    /// be read from it.
    /// </summary>
    public string Expression { get; }

    /// <summary>
    /// Gets the name of the language the expression was evaluated for, or <see langword="null"/> when the error is a
    /// syntax error found before any language ran.
    /// </summary>
    public string? Language { get; }
}
