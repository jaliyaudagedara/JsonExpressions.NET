using System.Text.Json;
using System.Text.Json.Nodes;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET;

/// <summary>
/// Evaluates or validates the <c>${{ }}</c> expressions in JSON. It is thread-safe: create one and reuse it.
/// </summary>
/// <remarks>
/// A string that is one marker gets the result of the expression, with its type. With text around a marker, the
/// result is a string. Property names are not evaluated.
/// </remarks>
public class JsonExpressionEvaluator
{
    // The longest delay CancellationTokenSource.CancelAfter accepts.
    private const long MaxDocumentTimeoutMilliseconds = uint.MaxValue - 1;

    private readonly IExpressionLanguage _language;

    private readonly TimeSpan _documentTimeout;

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

        TimeSpan documentTimeout = options.DocumentTimeout;
        bool isInRange = documentTimeout > TimeSpan.Zero
            && documentTimeout.TotalMilliseconds <= MaxDocumentTimeoutMilliseconds;

        if (!isInRange && documentTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                $"{nameof(options)}.{nameof(options.DocumentTimeout)}",
                documentTimeout,
                $"The option '{nameof(options.DocumentTimeout)}' must be positive and at most about 49 days, or "
                + "Timeout.InfiniteTimeSpan.");
        }

        _language = language;
        _documentTimeout = documentTimeout;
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
    /// <param name="node">The document. It is not changed. For JSON text, use <see cref="EvaluateJson"/>.</param>
    /// <param name="context">The variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>A new document, or <see langword="null"/> for a JSON null.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">An object has the same property name twice.</exception>
    /// <exception cref="JsonException">
    /// The document is nested more than 64 levels deep, or has a value that can't be read as JSON.
    /// </exception>
    /// <exception cref="JsonExpressionException">An expression is not valid, failed, or passed a limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateNode(
        JsonNode? node,
        ExpressionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return EvaluateDocument(node, stringsAsWritten: null, context, cancellationToken);
    }

    /// <summary>
    /// Evaluates every expression in JSON text.
    /// </summary>
    /// <param name="json">
    /// The document. For one string that is not JSON text, use <see cref="EvaluateString"/>.
    /// </param>
    /// <param name="context">The variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>A new document, or <see langword="null"/> for a JSON null.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="json"/> or <paramref name="context"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="JsonException">
    /// The text around the code of the markers is not valid JSON, has the same property name twice, or is nested more
    /// than 64 levels deep.
    /// </exception>
    /// <exception cref="JsonExpressionException">An expression is not valid, failed, or passed a limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateJson(
        string json,
        ExpressionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        (JsonNode? document, StringsAsWritten? stringsAsWritten) = DocumentParser.Parse(json, _language);

        return EvaluateDocument(document, stringsAsWritten, context, cancellationToken);
    }

    /// <summary>
    /// Evaluates every expression in one string, such as <c>Hi ${{ customer.name }}</c>.
    /// </summary>
    /// <param name="value">The string. It is not read as JSON.</param>
    /// <param name="context">The variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>
    /// The result with its type if the string is one marker, otherwise a string. <see langword="null"/> is a JSON null.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> or <paramref name="context"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="JsonExpressionException">An expression is not valid, failed, or passed a limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateString(
        string value,
        ExpressionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        return EvaluateNode(JsonValue.Create(value), context, cancellationToken);
    }

    /// <summary>
    /// Finds the mistakes in the expressions of a node, without running them.
    /// </summary>
    /// <param name="node">The document. For JSON text, use <see cref="ValidateJson"/>.</param>
    /// <param name="variableNames">The names of the variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the validation.</param>
    /// <returns>
    /// At most one mistake for each expression, in the order of the document. An empty list means that no mistake was
    /// found, not that every expression will work.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="variableNames"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// A name in <paramref name="variableNames"/> is not valid, or an object has the same property name twice.
    /// </exception>
    /// <exception cref="JsonException">
    /// The document is nested more than 64 levels deep, or has a value that can't be read as JSON.
    /// </exception>
    /// <exception cref="JsonExpressionException">The validation took longer than the time limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public IReadOnlyList<JsonExpressionError> ValidateNode(
        JsonNode? node,
        IEnumerable<string> variableNames,
        CancellationToken cancellationToken = default)
    {
        return ValidateDocument(node, stringsAsWritten: null, ToSet(variableNames), cancellationToken);
    }

    /// <summary>
    /// Finds the mistakes in the expressions of JSON text, without running them.
    /// </summary>
    /// <param name="json">
    /// The document. For one string that is not JSON text, use <see cref="ValidateString"/>.
    /// </param>
    /// <param name="variableNames">The names of the variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the validation.</param>
    /// <returns>
    /// At most one mistake for each expression, in the order of the document. An empty list means that no mistake was
    /// found, not that every expression will work.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="json"/> or <paramref name="variableNames"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">A name in <paramref name="variableNames"/> is not valid.</exception>
    /// <exception cref="JsonException">
    /// The text around the code of the markers is not valid JSON, has the same property name twice, or is nested more
    /// than 64 levels deep.
    /// </exception>
    /// <exception cref="JsonExpressionException">The validation took longer than the time limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public IReadOnlyList<JsonExpressionError> ValidateJson(
        string json,
        IEnumerable<string> variableNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        HashSet<string> names = ToSet(variableNames);
        cancellationToken.ThrowIfCancellationRequested();

        (JsonNode? document, StringsAsWritten? stringsAsWritten) = DocumentParser.Parse(json, _language);

        return ValidateDocument(document, stringsAsWritten, names, cancellationToken);
    }

    /// <summary>
    /// Finds the mistakes in the expressions of one string, without running them.
    /// </summary>
    /// <param name="value">The string. It is not read as JSON.</param>
    /// <param name="variableNames">The names of the variables that the expressions can read.</param>
    /// <param name="cancellationToken">Cancels the validation.</param>
    /// <returns>
    /// At most one mistake for each expression, in their order in the string. An empty list means that no mistake was
    /// found, not that every expression will work.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> or <paramref name="variableNames"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">A name in <paramref name="variableNames"/> is not valid.</exception>
    /// <exception cref="JsonExpressionException">The validation took longer than the time limit.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public IReadOnlyList<JsonExpressionError> ValidateString(
        string value,
        IEnumerable<string> variableNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        return ValidateNode(JsonValue.Create(value), variableNames, cancellationToken);
    }

    private static HashSet<string> ToSet(IEnumerable<string> variableNames)
    {
        ArgumentNullException.ThrowIfNull(variableNames);

        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (string? name in variableNames)
        {
            if (name is null || !ExpressionContext.IsValidName(name))
            {
                throw new ArgumentException(LanguageMessages.NameNotValid(name), nameof(variableNames));
            }

            names.Add(name);
        }

        return names;
    }

    private JsonNode? EvaluateDocument(
        JsonNode? document,
        StringsAsWritten? stringsAsWritten,
        ExpressionContext context,
        CancellationToken cancellationToken)
    {
        using DocumentDeadline deadline = StartDeadline(cancellationToken);

        return new DocumentEvaluation(_language, deadline, stringsAsWritten, context, _maxOutputLength).Walk(document);
    }

    private IReadOnlyList<JsonExpressionError> ValidateDocument(
        JsonNode? document,
        StringsAsWritten? stringsAsWritten,
        IReadOnlySet<string> variableNames,
        CancellationToken cancellationToken)
    {
        using DocumentDeadline deadline = StartDeadline(cancellationToken);
        DocumentValidation validation = new(_language, deadline, stringsAsWritten, variableNames);
        validation.Walk(document);

        return validation.Errors;
    }

    private DocumentDeadline StartDeadline(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return new DocumentDeadline(_documentTimeout, _timeProvider, cancellationToken);
    }
}
