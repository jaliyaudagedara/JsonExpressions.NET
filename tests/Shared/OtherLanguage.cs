using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// A language that no package of JsonExpressions.NET has. The result of an expression is its text.
/// </summary>
internal sealed class OtherLanguage : IExpressionLanguage
{
    public string Name => "Other";

    public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
    {
        return JsonValue.Create(expression);
    }

    public void Validate(string expression, IReadOnlySet<string> variableNames, CancellationToken cancellationToken)
    {
        // Every text is an expression of this language.
    }
}
