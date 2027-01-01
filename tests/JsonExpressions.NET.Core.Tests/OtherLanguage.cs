using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

/// <summary>
/// A language that no package of JsonExpressions.NET has. The result of an expression is its text.
/// </summary>
internal sealed class OtherLanguage : IExpressionLanguage
{
    public string Name => "Other";

    public JsonNode? Evaluate(
        string expression,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken)
    {
        return JsonValue.Create(expression);
    }
}
