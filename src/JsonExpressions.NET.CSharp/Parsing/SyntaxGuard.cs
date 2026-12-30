using JsonExpressions.NET.CSharp.Compiling;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace JsonExpressions.NET.CSharp.Parsing;

/// <summary>
/// Finds what C# allows, but would change or show the generated code around some text.
/// </summary>
internal static class SyntaxGuard
{
    /// <summary>
    /// Gives an error for the first such thing, or <see langword="null"/>.
    /// </summary>
    public static CompileError? FindError(
        SyntaxNode root,
        IEnumerable<(SyntaxTrivia Trivia, int Position)> allTrivia,
        Func<int, LinePosition> findPosition)
    {
        foreach ((SyntaxTrivia trivia, int position) in allTrivia)
        {
            if (trivia.IsDirective)
            {
                return CompileError.At(
                    findPosition(position),
                    $"The preprocessor directive '{trivia.ToString().Trim()}' cannot be used here.");
            }
        }

        foreach (SyntaxToken token in root.DescendantTokens())
        {
            string? problem = FindProblem(token);

            if (problem is not null)
            {
                return CompileError.At(findPosition(token.SpanStart), problem);
            }
        }

        return null;
    }

    private static string? FindProblem(SyntaxToken token)
    {
        bool isOfGeneratedCode = token.IsKind(SyntaxKind.ThisKeyword)
            || token.IsKind(SyntaxKind.BaseKeyword)
            || IsAwaitOrYieldOfGeneratedMethod(token);

        if (isOfGeneratedCode)
        {
            return $"The keyword '{token.Text}' cannot be used here.";
        }

        return token.IsKind(SyntaxKind.IdentifierToken)
            && token.ValueText.StartsWith(SourceNames.GeneratedPrefix, StringComparison.Ordinal)
                ? $"The name '{token.ValueText}' cannot start with '{SourceNames.GeneratedPrefix}'."
                : null;
    }

    // An await or a yield inside a lambda or a local function of the text is the author's own, and C# says what that
    // function needs. Outside one, it would change the generated method.
    private static bool IsAwaitOrYieldOfGeneratedMethod(SyntaxToken token)
    {
        return (token.IsKind(SyntaxKind.AwaitKeyword) || token.IsKind(SyntaxKind.YieldKeyword))
            && token.Parent is { } parent
            && !parent.Ancestors().Any(IsFunctionOfTheText);
    }

    private static bool IsFunctionOfTheText(SyntaxNode node)
    {
        return node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax;
    }
}
