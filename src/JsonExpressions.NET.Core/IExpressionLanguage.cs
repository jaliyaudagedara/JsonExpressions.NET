using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Evaluates the text of a <c>${{ expr }}</c> marker. <see cref="JsonExpressionEvaluator"/> finds the markers
/// and checks their syntax, and the language evaluates everything inside them.
/// </summary>
/// <remarks>
/// <para>
/// Implementations must be thread-safe: one evaluator can be shared between threads, so members may run
/// concurrently, even for the same context.
/// </para>
/// <para>
/// Never silently change the value of a number from the context. Keep a number the language cannot hold exact
/// another way, or throw.
/// </para>
/// </remarks>
public interface IExpressionLanguage
{
    /// <summary>
    /// Gets the language name, reported in <see cref="JsonExpressionException.Language"/>. The evaluator reads it
    /// once, in its constructor, and rejects a name that is null or white space.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Evaluates one expression against the context.
    /// </summary>
    /// <remarks>
    /// Throw when the expression fails, when its result is a function, or when the language cannot use a name, a
    /// function or a library in the context. The evaluator wraps the exception in a
    /// <see cref="JsonExpressionException"/>, except an <see cref="OutOfMemoryException"/> or a cancellation by the
    /// caller.
    /// </remarks>
    /// <param name="expression">The trimmed text between <c>${{</c> and <c>}}</c>. It is never empty.</param>
    /// <param name="context">
    /// The named data, functions and libraries the expression can use. Do not change it, or any node inside its data.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancelled when the caller cancels or the evaluation passes
    /// <see cref="JsonExpressionEvaluatorOptions.DocumentTimeout"/>.
    /// </param>
    /// <returns>
    /// A new node, or <see langword="null"/> for a JSON null. It must be writable as JSON and must not nest the
    /// document more than 64 levels deep. It counts towards
    /// <see cref="JsonExpressionEvaluatorOptions.MaxOutputLength"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is cancelled.</exception>
    JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken);

    /// <summary>
    /// Returns whether expressions in this language can call <paramref name="contextFunction"/>. The default is
    /// <see langword="false"/>, and the evaluator then refuses the context with an <see cref="ArgumentException"/>.
    /// </summary>
    /// <remarks>
    /// Return <see langword="true"/> only for forms of function the language recognizes, such as one whose
    /// <see cref="ExpressionFunction.Source"/> is not <see langword="null"/>: a later version can add other forms.
    /// Return quickly and do not throw: this runs before <see cref="Evaluate"/>, outside
    /// <see cref="JsonExpressionEvaluatorOptions.DocumentTimeout"/>, and an exception reaches the caller unwrapped.
    /// </remarks>
    /// <param name="contextFunction">A function from <see cref="ExpressionContext.Functions"/>.</param>
    /// <returns><see langword="true"/> when the language can make the function callable by its name.</returns>
    bool SupportsFunction(ExpressionFunction contextFunction) => false;

    /// <summary>
    /// Returns whether expressions in this language can use <paramref name="contextLibrary"/>. The default is
    /// <see langword="false"/>, and the evaluator then refuses the context with an <see cref="ArgumentException"/>.
    /// </summary>
    /// <remarks>
    /// The rules of <see cref="SupportsFunction"/> apply here too. Hosts pass one <see cref="ExpressionLibrary"/>
    /// instance to many contexts, so prepare it once for each instance when that is costly.
    /// </remarks>
    /// <param name="contextLibrary">A library from <see cref="ExpressionContext.Libraries"/>.</param>
    /// <returns><see langword="true"/> when the language can make the library readable by its name.</returns>
    bool SupportsLibrary(ExpressionLibrary contextLibrary) => false;
}
