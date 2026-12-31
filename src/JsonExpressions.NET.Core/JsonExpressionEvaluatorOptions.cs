namespace JsonExpressions.NET;

/// <summary>
/// The limits for one document, with all its expressions. The limits for one expression are options of the language.
/// </summary>
/// <remarks>
/// The evaluator copies the options when it is created. A later change has no effect on it.
/// </remarks>
public sealed class JsonExpressionEvaluatorOptions
{
    /// <summary>
    /// Gets or sets the time that evaluating one document may take. The default is 30 seconds.
    /// </summary>
    /// <remarks>
    /// Use <see cref="Timeout.InfiniteTimeSpan"/> for no limit. An evaluation that takes longer throws a
    /// <see cref="JsonExpressionException"/>. A C# expression can't be stopped: the exception comes when it ends.
    /// </remarks>
    public TimeSpan DocumentTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets how many characters the results of one evaluation may have together. The default is 16,777,216. An
    /// evaluation that gives more throws a <see cref="JsonExpressionException"/>.
    /// </summary>
    public int MaxOutputLength { get; set; } = 16 * 1024 * 1024;
}
