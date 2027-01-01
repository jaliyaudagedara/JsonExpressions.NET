using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// The language of one evaluation, which looks for the end of no more markers once the evaluation must end.
/// </summary>
internal sealed class DeadlineLanguage : IExpressionLanguage
{
    private readonly IExpressionLanguage _language;

    private readonly EvaluationDeadline _evaluationDeadline;

    public DeadlineLanguage(IExpressionLanguage language, EvaluationDeadline evaluationDeadline)
    {
        _language = language;
        _evaluationDeadline = evaluationDeadline;
    }

    public string Name => _language.Name;

    public int FindExpressionEnd(string code)
    {
        _evaluationDeadline.ThrowIfPassed();

        return _language.FindExpressionEnd(code);
    }

    public JsonNode? Evaluate(
        string expression,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken)
    {
        return _language.Evaluate(expression, expressionContext, cancellationToken);
    }
}
