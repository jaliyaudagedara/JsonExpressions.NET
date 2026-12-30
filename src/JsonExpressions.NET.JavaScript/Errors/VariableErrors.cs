using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Errors;

/// <summary>
/// Creates the exceptions for variables that JavaScript cannot use.
/// </summary>
internal static class VariableErrors
{
    public static ArgumentException CreateReservedNameException(string name)
    {
        return new ArgumentException(
            $"The variable name '{name}' is reserved in JavaScript. Give the variable another name.");
    }

    public static ArgumentException CreateNameTakenException(string kind, string name)
    {
        return new ArgumentException(LanguageMessages.VariableHasNameOf(kind, name));
    }

    public static ArgumentException CreateCannotBindException(string name, Exception innerException)
    {
        return new ArgumentException(
            $"{JavaScriptExpressionLanguage.LanguageName} cannot use the variable '{name}'.",
            innerException);
    }
}
