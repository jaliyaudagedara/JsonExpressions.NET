using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json.Nodes;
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
    private CompiledCode(CompilationScope scope, LibraryTypes libraries, CompiledFunctions functions)
    {
        Scope = scope;
        Libraries = libraries;
        Functions = functions;
    }

    public CompilationScope Scope { get; }

    public LibraryTypes Libraries { get; }

    public CompiledFunctions Functions { get; }

    public static CompiledCode Empty { get; } = new(
        CompilationScope.Default,
        LibraryTypes.None,
        CompiledFunctions.None);

    /// <summary>
    /// Throws when a context has a variable with the name of a function or a library. The language cannot know the
    /// variables when it is created, so every expression checks.
    /// </summary>
    public void ThrowIfNameOfVariable(IReadOnlyDictionary<string, JsonNode?> variables)
    {
        ThrowIfNameOfVariable(variables, Functions.Names, LanguageMessages.FunctionKind);
        ThrowIfNameOfVariable(variables, Libraries.Names, LanguageMessages.LibraryKind);
    }

    /// <summary>
    /// Gives this code with more usings, references, functions and libraries. Only the new functions are compiled, all
    /// together, with what this code has and with the new usings and references.
    /// </summary>
    /// <exception cref="InvalidOperationException">C# cannot use one of them, or a name is taken.</exception>
    public CompiledCode With(
        IReadOnlyList<string> usings,
        IReadOnlyList<Assembly> references,
        CSharpFunction[] functions,
        KeyValuePair<string, Type>[] libraries)
    {
        CompilationScope scope = Scope.With(usings, references);

        if (ReferenceEquals(scope, Scope) && functions.Length == 0 && libraries.Length == 0)
        {
            return this;
        }

        BuilderNames names = new(CSharpExpressionLanguage.LanguageName, ObjectMembers.Names.Contains, FindKind);
        foreach (CSharpFunction function in functions)
        {
            AddName(names, LanguageMessages.FunctionKind, function.Name);
        }

        foreach ((string name, _) in libraries)
        {
            AddName(names, LanguageMessages.LibraryKind, name);
        }

        LibraryTypes libraryTypes = Libraries.With(libraries);

        return new CompiledCode(scope, libraryTypes, FunctionCompiler.Compile(functions, Functions, libraryTypes, scope));
    }

    private static void ThrowIfNameOfVariable(
        IReadOnlyDictionary<string, JsonNode?> variables,
        ImmutableArray<string> names,
        string kind)
    {
        foreach (string name in names)
        {
            if (variables.ContainsKey(name))
            {
                throw new ArgumentException(LanguageMessages.VariableHasNameOf(kind, name));
            }
        }
    }

    private static void AddName(BuilderNames names, string kind, string name)
    {
        if (!names.TryAdd(kind, name, out string? problem))
        {
            throw CodeErrors.CreateRefusedException(kind, name, problem);
        }
    }

    private string? FindKind(string name)
    {
        if (Functions.Names.Contains(name))
        {
            return LanguageMessages.FunctionKind;
        }

        return Libraries.Names.Contains(name) ? LanguageMessages.LibraryKind : null;
    }
}
