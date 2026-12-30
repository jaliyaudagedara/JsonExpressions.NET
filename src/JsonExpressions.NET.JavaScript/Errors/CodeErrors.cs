using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Errors;

/// <summary>
/// Creates the exceptions for a function or a library that JavaScript cannot use.
/// </summary>
internal static class CodeErrors
{
    public static InvalidOperationException CreateRefusedException(string kind, string name, string problem)
    {
        return CreateRefusedException(kind, name, new ArgumentException(problem));
    }

    public static InvalidOperationException CreateRefusedException(string kind, string name, Exception cause)
    {
        return new InvalidOperationException(
            LanguageMessages.CannotUse(JavaScriptExpressionLanguage.LanguageName, kind, name),
            cause);
    }
}
