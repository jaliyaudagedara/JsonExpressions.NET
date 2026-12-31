using JsonExpressions.NET.CSharp.Compiling;
using JsonExpressions.NET.Shared;
using Microsoft.CodeAnalysis;

namespace JsonExpressions.NET.CSharp.Functions;

/// <summary>
/// Writes the functions that are delegates: each is a field with the delegate's own type, so C# checks a call.
/// </summary>
/// <remarks>
/// The fields are not static, because a static field would keep a delegate for as long as the assembly is loaded.
/// </remarks>
internal static class DelegateFunctions
{
    /// <summary>
    /// Creates the file with the constructor of the class, which gets the delegates of the language.
    /// </summary>
    public static SyntaxTree CreateClassFile(CompiledFunctions existing)
    {
        string baseClass = existing.ClassName is null ? string.Empty : $" : {existing.ClassName}({SourceNames.Delegates})";

        return CreateFile(
            $$"""
            public partial class {{existing.NextClassName}}(global::System.Delegate[] {{SourceNames.Delegates}}){{baseClass}}
            {
            }
            """);
    }

    /// <summary>
    /// Creates a file for each delegate, with its field.
    /// </summary>
    /// <exception cref="InvalidOperationException">C# cannot use the type of a delegate.</exception>
    public static Dictionary<string, SyntaxTree> CreateFieldFiles(
        IEnumerable<CSharpFunction> delegates,
        CompiledFunctions existing)
    {
        Dictionary<string, SyntaxTree> files = [];
        foreach ((string name, _, Delegate? function) in delegates)
        {
            Type type = function!.GetType();

            // The type that C# makes for a lambda is not public either, and only this message says what to do about it.
            if (!type.IsVisible)
            {
                throw BuilderErrors.CreateRefusedException(
                    CSharpExpressionLanguage.LanguageName,
                    LanguageMessages.FunctionKind,
                    name,
                    $"The function has the type '{type}', which is not public or has a type argument that is not "
                    + "public. Cast the lambda or the method to a Func, an Action or a public delegate type, with "
                    + "public type arguments.");
            }

            int index = existing.Delegates.Length + files.Count;
            string typeName = TypeNames.Write(type);

            // With an @, because the name of a function can be a C# keyword.
            files.Add(name, CreateFile(
                $$"""
                public partial class {{existing.NextClassName}}
                {
                    public readonly {{typeName}} @{{name}} = ({{typeName}}){{SourceNames.Delegates}}[{{index}}];
                }
                """));
        }

        return files;
    }

    private static SyntaxTree CreateFile(string type)
    {
        return CompilationFactory.Parse(GeneratedSource.CreateFile(CompilationScope.Default, string.Empty, type));
    }
}
