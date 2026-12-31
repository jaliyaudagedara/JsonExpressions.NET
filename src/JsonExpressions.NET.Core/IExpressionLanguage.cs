using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// A language for the expressions in <c>${{ }}</c>.
/// </summary>
/// <remarks>
/// It must be thread-safe. It must not round the number of a variable: keep it exact, or throw.
/// </remarks>
public interface IExpressionLanguage
{
    /// <summary>
    /// Gets the name of the language, for <see cref="JsonExpressionException.Language"/>.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Finds the <c>}}</c> that ends an expression. The default counts quotes and braces: implement it if the language
    /// has comments, or other quotes.
    /// </summary>
    /// <param name="code">The text after a <c>${{</c>. It can go on after the <c>}}</c>, or stop anywhere.</param>
    /// <returns>The index of the <c>}}</c>, or -1 if there is none or the code can't be read.</returns>
    int FindExpressionEnd(string code)
    {
        return ExpressionEnd.FindDefault(code);
    }

    /// <summary>
    /// Evaluates one expression. If it fails, throw any exception: the app gets it as the inner exception of a
    /// <see cref="JsonExpressionException"/>.
    /// </summary>
    /// <param name="expression">The text between <c>${{</c> and <c>}}</c>, trimmed and never empty.</param>
    /// <param name="context">The variables. Do not change them.</param>
    /// <param name="cancellationToken">Cancelled by the app, or by the timeout of the evaluation.</param>
    /// <returns>A new node, or <see langword="null"/> for a JSON null. Never return a node that you keep.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is cancelled.</exception>
    JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken);

    /// <summary>
    /// Checks one expression without running it. If it has a mistake, throw any exception. Never refuse an expression
    /// that <see cref="Evaluate"/> can run.
    /// </summary>
    /// <param name="expression">The text between <c>${{</c> and <c>}}</c>, trimmed and never empty.</param>
    /// <param name="variableNames">The names of the variables. They are valid, as in a context.</param>
    /// <param name="cancellationToken">Cancelled by the app, or by the timeout of the validation.</param>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is cancelled.</exception>
    void Validate(string expression, IReadOnlySet<string> variableNames, CancellationToken cancellationToken);
}
