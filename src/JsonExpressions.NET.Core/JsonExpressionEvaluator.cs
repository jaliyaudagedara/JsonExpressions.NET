using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Evaluates the <c>${{ }}</c> expressions in JSON. It is thread-safe: create one and reuse it.
/// </summary>
/// <remarks>
/// A string that is one marker gets the result of the expression, with its type. With text around a marker, the
/// result is a string. Property names are not evaluated.
/// </remarks>
public class JsonExpressionEvaluator
{
    // The longest delay CancellationTokenSource.CancelAfter accepts.
    private const long MaxEvaluationTimeoutMilliseconds = uint.MaxValue - 1;

    private readonly IExpressionLanguage _language;

    private readonly TimeSpan _evaluationTimeout;

    private readonly int _maxOutputLength;

    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Creates an evaluator.
    /// </summary>
    /// <param name="language">The language of the expressions.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The language has no name.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option has a value that is not allowed.</exception>
    public JsonExpressionEvaluator(IExpressionLanguage language, JsonExpressionEvaluatorOptions? options = null)
        : this(language, options, TimeProvider.System)
    {
    }

    internal JsonExpressionEvaluator(
        IExpressionLanguage language,
        JsonExpressionEvaluatorOptions? options,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(language);

        if (string.IsNullOrWhiteSpace(language.Name))
        {
            throw new ArgumentException("The language's Name must not be null or white space.", nameof(language));
        }

        options ??= new JsonExpressionEvaluatorOptions();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxOutputLength);

        TimeSpan evaluationTimeout = options.EvaluationTimeout;
        bool isInRange = evaluationTimeout > TimeSpan.Zero
            && evaluationTimeout.TotalMilliseconds <= MaxEvaluationTimeoutMilliseconds;

        if (!isInRange && evaluationTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                $"{nameof(options)}.{nameof(options.EvaluationTimeout)}",
                evaluationTimeout,
                $"The option '{nameof(options.EvaluationTimeout)}' must be positive and at most about 49 days, or "
                + "Timeout.InfiniteTimeSpan.");
        }

        _language = language;
        _evaluationTimeout = evaluationTimeout;
        _maxOutputLength = options.MaxOutputLength;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Returns whether a string has a <c>${{</c>. The expression can still be invalid.
    /// </summary>
    /// <param name="value">The string value.</param>
    /// <returns><see langword="true"/> if the string has a <c>${{</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public static bool ContainsExpression(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.Contains(StringValueParser.MarkerStart, StringComparison.Ordinal);
    }

    /// <summary>
    /// Evaluates every expression in a node.
    /// </summary>
    /// <param name="node">The JSON. It is not changed. For JSON text, use <see cref="EvaluateJson"/>.</param>
    /// <param name="expressionContext">The variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>The result, as a new node, or <see langword="null"/> for a JSON null.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="expressionContext"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">An object has the same property name twice.</exception>
    /// <exception cref="JsonException">
    /// The JSON is nested more than 64 levels deep, or has a value that can't be read as JSON.
    /// </exception>
    /// <exception cref="JsonExpressionException">An expression is not valid, failed, or passed a limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateNode(
        JsonNode? node,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expressionContext);

        return EvaluateDocument(node, stringsAsWritten: null, expressionContext, cancellationToken);
    }

    /// <summary>
    /// Evaluates every expression in JSON text.
    /// </summary>
    /// <param name="json">
    /// The JSON text. For one string that is not JSON, use <see cref="EvaluateString"/>.
    /// </param>
    /// <param name="expressionContext">The variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>The result, as a new node, or <see langword="null"/> for a JSON null.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="json"/> or <paramref name="expressionContext"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="JsonException">
    /// The text around the code of the markers is not valid JSON, has the same property name twice, or is nested more
    /// than 64 levels deep.
    /// </exception>
    /// <exception cref="JsonExpressionException">An expression is not valid, failed, or passed a limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateJson(
        string json,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(expressionContext);
        cancellationToken.ThrowIfCancellationRequested();

        (JsonNode? document, StringsAsWritten? stringsAsWritten) = DocumentParser.Parse(json, _language);

        return EvaluateDocument(document, stringsAsWritten, expressionContext, cancellationToken);
    }

    /// <summary>
    /// Evaluates every expression in one string, such as <c>Hi ${{ customer.name }}</c>.
    /// </summary>
    /// <param name="value">The string. It is not read as JSON.</param>
    /// <param name="expressionContext">The variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>
    /// The result with its type if the string is one marker, otherwise a string. <see langword="null"/> is a JSON null.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> or <paramref name="expressionContext"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="JsonExpressionException">An expression is not valid, failed, or passed a limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateString(
        string value,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        return EvaluateNode(JsonValue.Create(value), expressionContext, cancellationToken);
    }

    private JsonNode? EvaluateDocument(
        JsonNode? document,
        StringsAsWritten? stringsAsWritten,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using EvaluationDeadline evaluationDeadline = new(_evaluationTimeout, _timeProvider, cancellationToken);
        DocumentEvaluation documentEvaluation = new(
            _language,
            evaluationDeadline,
            stringsAsWritten,
            expressionContext,
            _maxOutputLength);

        return documentEvaluation.EvaluateNode(document);
    }
}
