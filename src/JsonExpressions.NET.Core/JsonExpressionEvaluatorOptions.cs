namespace JsonExpressions.NET;

/// <summary>
/// Options for <see cref="JsonExpressionEvaluator"/>.
/// </summary>
public sealed class JsonExpressionEvaluatorOptions
{
    /// <summary>
    /// Gets the time allowed for each evaluation: one call to <see cref="JsonExpressionEvaluator.EvaluateJson"/>,
    /// <see cref="JsonExpressionEvaluator.EvaluateNode"/> or <see cref="JsonExpressionEvaluator.EvaluateString"/>,
    /// with all its expressions. The default is 30 seconds. Use <see cref="Timeout.InfiniteTimeSpan"/> for no limit.
    /// When a language ignores the cancellation token, the timeout is reported at the next expression, if there is
    /// one; an overrun in the last expression is not reported.
    /// </summary>
    public TimeSpan DocumentTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the most characters of text that the expressions may produce in each evaluation: one call to
    /// <see cref="JsonExpressionEvaluator.EvaluateJson"/>, <see cref="JsonExpressionEvaluator.EvaluateNode"/> or
    /// <see cref="JsonExpressionEvaluator.EvaluateString"/>. The default is 16,777,216 (16 Mi). A whole value counts
    /// as the length of its JSON text, and an expression among other text counts as the length of the text it
    /// inserts. Literal text and the rest of the document do not count. JSON text writes a character outside the
    /// Basic Multilingual Plane, such as an emoji, as two escapes, so in a whole value, or in an object or array
    /// inserted among other text, it counts as 12.
    /// </summary>
    public int MaxOutputLength { get; init; } = 16 * 1024 * 1024;
}
