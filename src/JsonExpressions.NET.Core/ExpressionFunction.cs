namespace JsonExpressions.NET;

/// <summary>
/// A function that expressions can call, added to a context with <see cref="ExpressionContext.WithFunction"/>.
/// </summary>
public sealed class ExpressionFunction
{
    internal ExpressionFunction(string source)
    {
        Source = source;
    }

    /// <summary>
    /// Gets the function's text, written in an expression language, or <see langword="null"/> when the function was
    /// not given as text.
    /// </summary>
    public string? Source { get; }
}
