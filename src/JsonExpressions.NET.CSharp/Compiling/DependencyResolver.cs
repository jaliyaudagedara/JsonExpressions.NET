using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Metadata;
using Microsoft.CodeAnalysis;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Gives Roslyn the assemblies of the app: those that generated code uses, and those that they need themselves.
/// </summary>
internal sealed class DependencyResolver : MetadataReferenceResolver
{
    public static readonly DependencyResolver Instance = new();

    private static readonly ConcurrentDictionary<Assembly, PortableExecutableReference> _references = new();

    // Their own dependencies are left out, because those are most of .NET.
    private static readonly ImmutableArray<PortableExecutableReference> _defaultReferences =
        [.. CompilationScope.DefaultAssemblies.Select(CreateVisibleReference)];

    private DependencyResolver()
    {
    }

    public override bool ResolveMissingAssemblies => true;

    /// <summary>
    /// Creates the references of a compilation. Text can name the types of the default assemblies and of the
    /// references of the scope. Only generated code can name those of the other assemblies.
    /// </summary>
    public static IEnumerable<MetadataReference> CreateReferences(CompilationScope scope, IEnumerable<Assembly> others)
    {
        return _defaultReferences
            .Concat(scope.References.Select(CreateVisibleReference))
            .Concat(others.Except(CompilationScope.DefaultAssemblies).Except(scope.References).Select(GetReference));
    }

    public override PortableExecutableReference? ResolveMissingAssembly(
        MetadataReference definition,
        AssemblyIdentity referenceIdentity)
    {
        if (_defaultReferences.Contains(definition))
        {
            return null;
        }

        try
        {
            return GetReference(Assembly.Load(new AssemblyName(referenceIdentity.GetDisplayName())));
        }
        catch (Exception exception) when (exception is IOException or BadImageFormatException)
        {
            // Many assemblies name others that an app does not have. C# gives an error only when the text needs one.
            return null;
        }
    }

    // Generated code has no #r directives.
    public override ImmutableArray<PortableExecutableReference> ResolveReference(
        string reference,
        string? baseFilePath,
        MetadataReferenceProperties properties)
    {
        return [];
    }

    public override bool Equals(object? other)
    {
        return ReferenceEquals(this, other);
    }

    public override int GetHashCode()
    {
        return 0;
    }

    private static PortableExecutableReference CreateVisibleReference(Assembly assembly)
    {
        return GetReference(assembly).WithAliases([MetadataReferenceProperties.GlobalAlias, SourceNames.AssembliesAlias]);
    }

    private static PortableExecutableReference GetReference(Assembly assembly)
    {
        return _references.GetOrAdd(assembly, CreateReference);
    }

    // From memory, not from a file, because a single-file app has none.
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "It owns nothing: the memory belongs to the loaded assembly.")]
    private static unsafe PortableExecutableReference CreateReference(Assembly assembly)
    {
        return assembly.TryGetRawMetadata(out byte* metadata, out int length)
            ? AssemblyMetadata
                .Create(ModuleMetadata.CreateFromMetadata((nint)metadata, length))
                .GetReference(aliases: [SourceNames.AssembliesAlias])
            : throw new InvalidOperationException($"C# cannot use the assembly '{assembly.GetName().Name}'.");
    }
}
