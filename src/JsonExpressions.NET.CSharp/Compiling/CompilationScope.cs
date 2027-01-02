using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using JsonExpressions.NET.Shared;
using Microsoft.CodeAnalysis.CSharp;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// The usings and the references of the text of a language: the default ones, and those that a builder added.
/// </summary>
internal sealed class CompilationScope
{
    // Without Microsoft.CSharp, so that dynamic does not compile: its cache of types would keep assemblies loaded.
    /// <summary>
    /// The assemblies whose types all text can name.
    /// </summary>
    public static readonly ImmutableArray<Assembly> DefaultAssemblies =
    [
        typeof(object).Assembly,
        Assembly.Load("System.Runtime"),
        typeof(SortedSet<>).Assembly,
        typeof(Enumerable).Assembly,
        typeof(Uri).Assembly,
        typeof(BigInteger).Assembly,
        typeof(Regex).Assembly,
        typeof(JsonSerializer).Assembly,
        typeof(SHA256).Assembly,
        typeof(JsonExpressionValue).Assembly,
    ];

    private const string UsingKind = "using";

    private static readonly ImmutableArray<string> _defaultNamespaces =
    [
        "System",
        "System.Collections.Generic",
        "System.Globalization",
        "System.Linq",
        "System.Text",
        "System.Text.Json",
        "System.Text.Json.Nodes",
        "System.Text.RegularExpressions",
        SourceNames.PackageName,
    ];

    // Those that were added to the default ones.
    private readonly ImmutableArray<string> _namespaces;

    private CompilationScope(ImmutableArray<string> namespaces, ImmutableArray<Assembly> references)
    {
        _namespaces = namespaces;
        UsingDirectives = string.Join(
            '\n',
            _defaultNamespaces
                .Concat(namespaces)
                .Select(CreateUsingDirective));
        References = references;
    }

    public static CompilationScope Default { get; } = new(namespaces: [], references: []);

    public string UsingDirectives { get; }

    /// <summary>
    /// Gets the references that were added to the default assemblies.
    /// </summary>
    public ImmutableArray<Assembly> References { get; }

    /// <summary>
    /// Gives this scope with more usings and references.
    /// </summary>
    /// <exception cref="InvalidOperationException">C# cannot use a using or a reference.</exception>
    public CompilationScope With(IReadOnlyList<string> usings, IReadOnlyList<Assembly> references)
    {
        ThrowIfAnyIsNull(usings, UsingKind);
        ThrowIfAnyIsNull(references, "reference");

        ImmutableArray<string> addedNamespaces =
        [
            .. usings
                .Except(_defaultNamespaces)
                .Except(_namespaces),
        ];
        ImmutableArray<Assembly> addedReferences =
        [
            .. references
                .Except(DefaultAssemblies)
                .Except(References),
        ];

        if (addedNamespaces.IsEmpty && addedReferences.IsEmpty)
        {
            return this;
        }

        CompilationScope compilationScope = new(
            [.. _namespaces, .. addedNamespaces],
            [.. References, .. addedReferences]);

        foreach (string name in addedNamespaces)
        {
            compilationScope.ThrowIfNotNamespace(name);
        }

        return compilationScope;
    }

    private static void ThrowIfAnyIsNull(IEnumerable<object?> entries, string kind)
    {
        if (entries.Contains(null))
        {
            throw new InvalidOperationException($"The builder has a {kind} that is null.");
        }
    }

    // With an @, because a part of the name of a namespace can be a C# keyword.
    private static string CreateUsingDirective(string name)
    {
        return $"using global::@{name.Replace(".", ".@", StringComparison.Ordinal)};";
    }

    private void ThrowIfNotNamespace(string name)
    {
        // This check alone keeps other text than a name out of the generated source.
        if (!name.Split('.').All(SyntaxFacts.IsValidIdentifier))
        {
            throw BuilderErrors.CreateRefusedException(
                CSharpExpressionLanguage.LanguageName,
                UsingKind,
                name,
                "A using is the name of a namespace alone, such as System.Numerics.");
        }

        if (CompileThread.Run(() => FindUsingError(name)) is { } compileError)
        {
            throw BuilderErrors.CreateRefusedException(
                CSharpExpressionLanguage.LanguageName,
                UsingKind,
                name,
                compileError.ToException());
        }
    }

    private CompileError? FindUsingError(string name)
    {
        CSharpCompilation compilation = CompilationFactory.Create(
            SourceNames.ExpressionAssemblyName,
            [CompilationFactory.Parse(CreateUsingDirective(name))],
            this);

        return CompileError.FromFirst(compilation.GetDiagnostics(), _ => null);
    }
}
