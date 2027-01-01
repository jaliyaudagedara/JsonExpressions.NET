using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Finds the names that C# text uses.
/// </summary>
internal static class NameFinder
{
    /// <summary>
    /// Finds the names that can be a variable, a function or a library: all except those after a dot.
    /// </summary>
    public static FrozenSet<string> FindIdentifiers(SyntaxNode root)
    {
        return FindIdentifierNodes(root)
            .Select(name => name.Identifier.ValueText)
            .ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Finds where some text uses a method with nothing before its name. Unlike a search for the name, it leaves out a
    /// parameter, a variable and a member with the same name.
    /// </summary>
    public static IEnumerable<IdentifierNameSyntax> FindMethodUses(
        SemanticModel semanticModel,
        FrozenSet<string> identifiers,
        SyntaxNode text,
        FrozenSet<string> methodNames,
        Func<IMethodSymbol, bool> isMethod,
        CancellationToken cancellationToken = default)
    {
        // Only then, because the compiler reads the whole text once more for it.
        if (!identifiers.Overlaps(methodNames))
        {
            return [];
        }

        return FindIdentifierNodes(text)
            .Where(name => methodNames.Contains(name.Identifier.ValueText)
                && IsMethod(semanticModel.GetSymbolInfo(name, cancellationToken)));

        // The candidates are there when the arguments are wrong, and for a method that is not called.
        bool IsMethod(SymbolInfo symbolInfo)
        {
            return symbolInfo.CandidateSymbols
                .Prepend(symbolInfo.Symbol)
                .OfType<IMethodSymbol>()
                .Any(isMethod);
        }
    }

    /// <summary>
    /// Finds the names that can be a property of the data: those read with <c>.</c>, <c>?.</c> or a property pattern. A
    /// name that is only called is a method.
    /// </summary>
    public static FrozenSet<string> FindPropertyNames(SyntaxNode root)
    {
        return root.DescendantNodesAndSelf()
            .Select(FindPropertyName)
            .OfType<IdentifierNameSyntax>()
            .Select(name => name.Identifier.ValueText)

            // C# refuses an extension member with the name of the type it extends.
            .Where(name => name != nameof(JsonExpressionValue))
            .ToFrozenSet(StringComparer.Ordinal);
    }

    private static IEnumerable<IdentifierNameSyntax> FindIdentifierNodes(SyntaxNode root)
    {
        return root.DescendantNodesAndSelf()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Parent is not MemberBindingExpressionSyntax
                && !(name.Parent is MemberAccessExpressionSyntax access && access.Name == name));
    }

    /// <summary>
    /// Gives the name that a node reads as a property, or <see langword="null"/> when it is no such read.
    /// </summary>
    private static SimpleNameSyntax? FindPropertyName(SyntaxNode node)
    {
        return node switch
        {
            MemberAccessExpressionSyntax access when !IsCalled(access) => access.Name,
            MemberBindingExpressionSyntax binding when !IsCalled(binding) => binding.Name,

            // The first name of { name: ... } or { customer.name: ... }. The others are member accesses.
            BaseExpressionColonSyntax { Parent: SubpatternSyntax } colon => FindFirstName(colon.Expression),
            _ => null,
        };
    }

    private static bool IsCalled(ExpressionSyntax expression)
    {
        return expression.Parent is InvocationExpressionSyntax invocation && invocation.Expression == expression;
    }

    private static SimpleNameSyntax? FindFirstName(ExpressionSyntax expression)
    {
        while (expression is MemberAccessExpressionSyntax access)
        {
            expression = access.Expression;
        }

        return expression as SimpleNameSyntax;
    }
}
