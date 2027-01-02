using System.Collections.Frozen;
using System.Reflection;
using JsonExpressions.NET.CSharp.Compiling;
using JsonExpressions.NET.CSharp.Functions;
using JsonExpressions.NET.CSharp.Libraries;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp.Expressions;

/// <summary>
/// What the expressions of a language are compiled with: its usings and references, its libraries and its functions. It
/// never changes: more of them give another one.
/// </summary>
internal sealed class CompiledCode
{
    private readonly FrozenDictionary<string, string> _kinds;

    private CompiledCode(
        CompilationScope compilationScope,
        LibraryTypes libraryTypes,
        CompiledFunctions compiledFunctions)
    {
        Scope = compilationScope;
        Libraries = libraryTypes;
        Functions = compiledFunctions;
        _kinds = compiledFunctions.Names
            .Select(name => KeyValuePair.Create(name, LanguageMessages.FunctionKind))
            .Concat(libraryTypes.Names.Select(name => KeyValuePair.Create(name, LanguageMessages.LibraryKind)))
            .ToFrozenDictionary(StringComparer.Ordinal);
    }

    public CompilationScope Scope { get; }

    public LibraryTypes Libraries { get; }

    public CompiledFunctions Functions { get; }

    public static CompiledCode Default { get; } = new(
        CompilationScope.Default,
        LibraryTypes.None,
        CompiledFunctions.None);

    /// <summary>
    /// Throws when a variable has the name of a function or a library. The language cannot know the variables when it
    /// is created, so every expression checks.
    /// </summary>
    public void CheckVariableNames(ExpressionContext expressionContext)
    {
        foreach (string name in expressionContext.Variables.Keys)
        {
            if (FindKind(name) is string kind)
            {
                throw new ArgumentException(LanguageMessages.VariableHasNameOf(kind, name));
            }
        }
    }

    /// <summary>
    /// Gives this code with more usings, references, functions and libraries. Only the new functions are compiled, all
    /// together, with what this code has and with the new usings and references.
    /// </summary>
    /// <exception cref="InvalidOperationException">C# cannot use one of them, or a name is taken.</exception>
    public CompiledCode With(
        IReadOnlyList<string> usings,
        IReadOnlyList<Assembly> references,
        IReadOnlyList<CSharpFunction> functions,
        IReadOnlyList<KeyValuePair<string, Type>> libraries)
    {
        CompilationScope compilationScope = Scope.With(usings, references);

        if (ReferenceEquals(compilationScope, Scope) && functions.Count == 0 && libraries.Count == 0)
        {
            return this;
        }

        BuilderNames builderNames = new(CSharpExpressionLanguage.LanguageName, ObjectMembers.Names.Contains, FindKind);
        foreach (CSharpFunction function in functions)
        {
            builderNames.Add(LanguageMessages.FunctionKind, function.Name);
        }

        foreach ((string name, _) in libraries)
        {
            builderNames.Add(LanguageMessages.LibraryKind, name);
        }

        LibraryTypes libraryTypes = Libraries.With(libraries);

        CompiledFunctions compiledFunctions = FunctionCompiler.Compile(
            functions,
            Functions,
            libraryTypes,
            compilationScope);

        return new CompiledCode(compilationScope, libraryTypes, compiledFunctions);
    }

    private string? FindKind(string name)
    {
        return _kinds.GetValueOrDefault(name);
    }
}
