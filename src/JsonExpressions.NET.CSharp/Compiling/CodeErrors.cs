using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Creates the exceptions for what a builder added and C# cannot use. The exception names it, and its inner exception
/// has the cause.
/// </summary>
internal static class CodeErrors
{
    /// <summary>
    /// Creates the exception for a problem with what the app gave the builder, such as a name that is taken.
    /// </summary>
    public static InvalidOperationException CreateRefusedException(string kind, string name, string problem)
    {
        return CreateRefusedException(kind, name, new ArgumentException(problem));
    }

    /// <summary>
    /// Creates the exception for what does not compile.
    /// </summary>
    public static InvalidOperationException CreateRefusedException(string kind, string name, CompileError error)
    {
        return CreateRefusedException(kind, name, CreateCause(error));
    }

    /// <summary>
    /// Creates the exception for functions that fail together, when it is not known which one is at fault.
    /// </summary>
    public static InvalidOperationException CreateRefusedFunctionsException(CompileError error)
    {
        return new InvalidOperationException(
            $"{CSharpExpressionLanguage.LanguageName} cannot use the functions.",
            CreateCause(error));
    }

    private static InvalidOperationException CreateRefusedException(string kind, string name, Exception cause)
    {
        return new InvalidOperationException(
            LanguageMessages.CannotUse(CSharpExpressionLanguage.LanguageName, kind, name),
            cause);
    }

    private static InvalidOperationException CreateCause(CompileError error)
    {
        return new InvalidOperationException(error.Message);
    }
}
