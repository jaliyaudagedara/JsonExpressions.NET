using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Finds the mistakes in the expressions of one document, without running them.
/// </summary>
internal sealed class DocumentValidation : DocumentWalk
{
    private readonly IReadOnlySet<string> _variableNames;

    private readonly List<JsonExpressionError> _errors = [];

    public DocumentValidation(
        IExpressionLanguage language,
        TimeSpan timeout,
        TimeProvider timeProvider,
        TypedStrings? typedStrings,
        IReadOnlySet<string> variableNames,
        CancellationToken callerToken,
        CancellationToken validationToken)
        : base(language, timeout, timeProvider, typedStrings, callerToken, validationToken)
    {
        _variableNames = variableNames;
    }

    /// <summary>
    /// Gets the mistakes, in the order of the document.
    /// </summary>
    public IReadOnlyList<JsonExpressionError> Errors => _errors;

    protected override JsonNode? VisitMarkers(string value, int stringIndex)
    {
        IReadOnlyList<StringValueSegment> segments = [];
        CollectError(() => segments = Parse(value, stringIndex));

        IEnumerable<string> expressions = segments
            .Where(segment => segment.IsExpression)
            .Select(segment => segment.Text);

        foreach (string expression in expressions)
        {
            CollectError(() => Run(expression, token => Validate(expression, token)));
        }

        // Nobody reads the new document.
        return null;
    }

    private bool Validate(string expression, CancellationToken cancellationToken)
    {
        Language.Validate(expression, _variableNames, cancellationToken);

        return true;
    }

    private void CollectError(Action step)
    {
        try
        {
            step();
        }
        catch (JsonExpressionException exception)
        {
            // The time limit gives this exception too, and is not a mistake of the expression.
            ThrowIfCanceledOrPastDeadline(exception.Expression);
            _errors.Add(new JsonExpressionError(exception));
        }
    }
}
