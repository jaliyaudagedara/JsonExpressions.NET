using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Evaluates the text of a <c>${{ expr }}</c> marker. <see cref="JsonExpressionEvaluator"/> finds the markers
/// and checks their syntax, and the language evaluates everything inside them.
/// </summary>
/// <remarks>
/// <para>
/// Never silently change the value of a number from the context. When the language cannot hold a number exactly,
/// such as a large integer in a language whose numbers are doubles, keep it exact another way or throw.
/// What an expression computes from a number follows the language's own arithmetic.
/// </para>
/// <para>
/// Every context name is an ASCII identifier, which <see cref="ExpressionContext"/> checks, and names either data or
/// a function, never both. Throw for a name the language cannot use, such as one of its reserved words.
/// </para>
/// <para>
/// To support functions, implement <see cref="SupportsFunction"/> and make every function in
/// <see cref="ExpressionContext.Functions"/> callable by its name. Core does not read a function's text. Throw for text
/// that is not a function in the language, and name the function in the message.
/// </para>
/// <para>
/// Implementations must be thread-safe: one evaluator can be shared between threads, so its members
/// may run concurrently, for the same context or for different ones. They must not change the nodes in
/// <see cref="ExpressionContext.Data"/>, or any node inside them, because those belong to the host.
/// </para>
/// <para>
/// When <see cref="Evaluate"/> throws, Core reports the exception as follows:
/// </para>
/// <list type="bullet">
/// <item><description>
/// An <see cref="OperationCanceledException"/> while the caller's token is cancelled is thrown to the caller as an
/// <see cref="OperationCanceledException"/> for the caller's token.
/// </description></item>
/// <item><description>
/// An <see cref="OperationCanceledException"/> after the evaluation has passed
/// <see cref="JsonExpressionEvaluatorOptions.DocumentTimeout"/> becomes a <see cref="JsonExpressionException"/> with
/// an inner <see cref="TimeoutException"/>.
/// </description></item>
/// <item><description>An <see cref="OutOfMemoryException"/> is not wrapped.</description></item>
/// <item><description>
/// Any other exception, including an <see cref="OperationCanceledException"/> when neither has been cancelled, is
/// wrapped in a <see cref="JsonExpressionException"/> with the message "The expression at '<c>path</c>' failed in
/// the '<c>Name</c>' language." and the exception as its <see cref="Exception.InnerException"/>.
/// </description></item>
/// </list>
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
    /// <param name="expression">The trimmed text between <c>${{</c> and <c>}}</c>. It is never empty.</param>
    /// <param name="context">The named data and functions the expression can use. Read it, never change it.</param>
    /// <param name="cancellationToken">
    /// Cancelled when the caller cancels or the evaluation passes
    /// <see cref="JsonExpressionEvaluatorOptions.DocumentTimeout"/>. The language must then throw
    /// <see cref="OperationCanceledException"/>. A language that ignores it is not stopped: the timeout is reported
    /// at the next expression, if there is one; an overrun in the last expression is not reported.
    /// </param>
    /// <returns>
    /// The result, or <see langword="null"/> for a JSON null. Core may put a node that has no parent into the
    /// result document as it is, so return a new node. A node that already has a parent, or that is one of the
    /// context's values, is cloned first. The result must be writable as JSON and must not nest the document more than
    /// 64 levels deep. It counts towards <see cref="JsonExpressionEvaluatorOptions.MaxOutputLength"/>. Throw for a
    /// result that has no JSON form, such as a function: <see langword="null"/> is for a null or a missing value.
    /// </returns>
    JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken);

    /// <summary>
    /// Returns whether expressions in this language can call <paramref name="contextFunction"/>. The default is
    /// <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// The evaluator asks once for each function in the context, at the start of each call and before
    /// <see cref="Evaluate"/>. It refuses a context with a function the language does not support, with an
    /// <see cref="ArgumentException"/>. Return <see langword="false"/> for a function whose
    /// <see cref="ExpressionFunction.Source"/> is <see langword="null"/>, unless the language can call it another way.
    /// Return quickly and do not throw: this runs outside
    /// <see cref="JsonExpressionEvaluatorOptions.DocumentTimeout"/>, and an exception reaches the caller unwrapped.
    /// A language that wraps another must forward the call to it.
    /// </remarks>
    /// <param name="contextFunction">A function from <see cref="ExpressionContext.Functions"/>.</param>
    /// <returns><see langword="true"/> when the language can make the function callable.</returns>
    bool SupportsFunction(ExpressionFunction contextFunction) => false;
}
