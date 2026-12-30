using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using JsonExpressions.NET.CSharp.Compiling;
using Microsoft.CodeAnalysis;

namespace JsonExpressions.NET.CSharp.Functions;

/// <summary>
/// The functions of a language, ready for generated code. It never changes: more functions give another one.
/// </summary>
/// <param name="Names">The names of the functions.</param>
/// <param name="Assemblies">
/// The assemblies with the functions, one for each builder that added some. Each has a class that derives from the one
/// before.
/// </param>
/// <param name="References">What C# reads the assemblies with.</param>
/// <param name="Delegates">
/// The functions that are delegates, in the order in which the classes read them.
/// </param>
internal sealed record CompiledFunctions(
    ImmutableArray<string> Names,
    ImmutableArray<Assembly> Assemblies,
    ImmutableArray<MetadataReference> References,
    Delegate[] Delegates)
{
    public static readonly CompiledFunctions None = new([], [], [], []);

    /// <summary>
    /// Gets the name of the class with all functions, or <see langword="null"/> when there are no functions. The class
    /// of an expression derives from it.
    /// </summary>
    public string? ClassName => Assemblies.IsEmpty ? null : WriteClassName(Assemblies.Length - 1);

    /// <summary>
    /// Gets the name of the class that more functions become.
    /// </summary>
    public string NextClassName => WriteClassName(Assemblies.Length);

    private static string WriteClassName(int number)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{SourceNames.FunctionClassPrefix}{number}");
    }
}
