namespace JsonExpressions.NET;

/// <summary>
/// A <see cref="JsonExpressionEvaluator"/> of one language, for apps that use more than one.
/// </summary>
/// <typeparam name="TLanguage">The type of the language.</typeparam>
public sealed class JsonExpressionEvaluator<TLanguage> : JsonExpressionEvaluator
    where TLanguage : IExpressionLanguage
{
    /// <summary>
    /// Creates an evaluator.
    /// </summary>
    /// <param name="language">The language of the expressions.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The language has no name.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option has a value that is not allowed.</exception>
    public JsonExpressionEvaluator(TLanguage language, JsonExpressionEvaluatorOptions? options = null)
        : base(language, options)
    {
    }
}
