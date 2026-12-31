using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

/// <summary>
/// A language that finds the end of a marker in its own way. It gives each expression back in angle brackets, and keeps
/// the length of every text that it is asked to end.
/// </summary>
internal sealed class EndFindingLanguage : IExpressionLanguage
{
    private readonly Func<string, int> _findExpressionEnd;

    public EndFindingLanguage(Func<string, int> findExpressionEnd)
    {
        _findExpressionEnd = findExpressionEnd;
    }

    /// <summary>
    /// Creates a language that reads quotes and braces, as a language without its own way does.
    /// </summary>
    public static EndFindingLanguage WithQuotesAndBraces()
    {
        return new EndFindingLanguage(code => ExpressionEnd.FindDefault(code));
    }

    /// <summary>
    /// Creates a language whose expressions end at the first <c>}}</c>, whatever is before it.
    /// </summary>
    public static EndFindingLanguage WithFirstEnd()
    {
        return new EndFindingLanguage(code => code.IndexOf("}}", StringComparison.Ordinal));
    }

    public string Name => "Lexing";

    public List<int> CodeLengths { get; } = [];

    public List<string> Calls { get; } = [];

    public int FindExpressionEnd(string code)
    {
        CodeLengths.Add(code.Length);

        return _findExpressionEnd(code);
    }

    public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
    {
        Calls.Add(expression);

        return JsonValue.Create($"<{expression}>");
    }

    public void Validate(string expression, IReadOnlySet<string> variableNames, CancellationToken cancellationToken)
    {
        Calls.Add(expression);
    }
}
