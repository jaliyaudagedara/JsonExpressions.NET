using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Compiles C# text with the options that all of this package's C# has.
/// </summary>
internal static class CompilationFactory
{
    public static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.CSharp14, DocumentationMode.None);

    // Warnings about code whose result is always the same, which can only be a mistake. Nobody would see a warning.
    private static readonly ImmutableArray<string> _mistakes =
    [
        // "order.status is string" is always false, because the data is a JsonExpressionValue.
        "CS0184",

        // "getName(order) == \"John Doe\"" compares two references when the function returns object.
        "CS0252",
        "CS0253",

        // The others are about null and a value that is never null, as in "order.items.Count() == null".
        "CS0458",
        "CS0464",
        "CS0472",
        "CS8073",

        // "(byte)order.id == 300"
        "CS0652",
    ];

    private static readonly CSharpCompilationOptions _compilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        checkOverflow: true,
        concurrentBuild: false,

        // The level of CS8073.
        warningLevel: 5,
        specificDiagnosticOptions: _mistakes.Select(id => KeyValuePair.Create(id, ReportDiagnostic.Error)),
        metadataReferenceResolver: DependencyResolver.Instance);

    /// <summary>
    /// Parses the text of one file. Call it on <see cref="CompileThread"/>.
    /// </summary>
    public static SyntaxTree Parse(string source, CancellationToken cancellationToken = default)
    {
        return CSharpSyntaxTree.ParseText(source, ParseOptions, cancellationToken: cancellationToken);
    }

    /// <param name="assemblyName">The name of the assembly that it becomes.</param>
    /// <param name="files">The generated files.</param>
    /// <param name="compilationScope">The references of the text.</param>
    /// <param name="assemblies">More assemblies of the app, which only generated code can name.</param>
    /// <param name="functions">The assemblies of the functions.</param>
    public static CSharpCompilation Create(
        string assemblyName,
        IEnumerable<SyntaxTree> files,
        CompilationScope compilationScope,
        IEnumerable<Assembly>? assemblies = null,
        IEnumerable<MetadataReference>? functions = null)
    {
        return CSharpCompilation.Create(
            assemblyName,
            files,
            DependencyResolver.CreateReferences(compilationScope, assemblies ?? []).Concat(functions ?? []),
            _compilationOptions);
    }

    /// <summary>
    /// Compiles an assembly. Call it on <see cref="CompileThread"/>.
    /// </summary>
    /// <returns>The assembly, or <see langword="null"/> and the errors.</returns>
    public static (byte[]? Image, ImmutableArray<Diagnostic> Diagnostics) Emit(
        CSharpCompilation compilation,
        CancellationToken cancellationToken = default)
    {
        using MemoryStream image = new();
        EmitResult result = compilation.Emit(image, cancellationToken: cancellationToken);

        return (result.Success ? image.ToArray() : null, result.Diagnostics);
    }
}
