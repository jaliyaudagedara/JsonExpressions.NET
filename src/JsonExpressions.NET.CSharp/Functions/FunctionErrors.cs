using JsonExpressions.NET.CSharp.Compiling;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp.Functions;

/// <summary>
/// Creates the exception for a function whose text C# cannot use.
/// </summary>
internal static class FunctionErrors
{
    public static InvalidOperationException CreateRefusedException(string name, CompileError compileError)
    {
        return BuilderErrors.CreateRefusedException(
            CSharpExpressionLanguage.LanguageName,
            LanguageMessages.FunctionKind,
            name,
            compileError.ToException());
    }
}
