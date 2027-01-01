using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// The methods that every class has from <see cref="object"/>, so also the generated ones.
/// </summary>
internal static class ObjectMembers
{
    public static readonly FrozenSet<string> Names = FrozenSet.Create(
        StringComparer.Ordinal,
        nameof(Equals),
        nameof(ReferenceEquals),
        nameof(ToString),
        nameof(GetHashCode),
        nameof(GetType),
        nameof(MemberwiseClone),

        // C# does not allow nameof for it.
        "Finalize");

    /// <summary>
    /// Gives an error when some text uses a method of the generated class, or <see langword="null"/>.
    /// </summary>
    public static CompileError? FindUse(
        SemanticModel semanticModel,
        FrozenSet<string> identifiers,
        SyntaxNode text,
        CancellationToken cancellationToken = default)
    {
        IdentifierNameSyntax? use = NameFinder
            .FindMethodUses(
                semanticModel,
                identifiers,
                text,
                Names,
                method => method.ContainingType.SpecialType == SpecialType.System_Object,
                cancellationToken)
            .FirstOrDefault();

        // C# accepts such a call. The message is the one it has for a name that does not exist.
        return use is null
            ? null
            : CompileError.At(
                use,
                $"The name '{use.Identifier.ValueText}' does not exist in the current context",
                "CS0103");
    }
}
