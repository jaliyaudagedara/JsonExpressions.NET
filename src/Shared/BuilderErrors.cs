namespace JsonExpressions.NET.Shared;

/// <summary>
/// Creates the exceptions for what a builder added and its language cannot use. The exception names it, and its inner
/// exception has the cause.
/// </summary>
internal static class BuilderErrors
{
    public static InvalidOperationException CreateRefusedException(
        string language,
        string kind,
        string name,
        string problem)
    {
        return CreateRefusedException(language, kind, name, new ArgumentException(problem));
    }

    public static InvalidOperationException CreateRefusedException(
        string language,
        string kind,
        string name,
        Exception cause)
    {
        return new InvalidOperationException($"{language} cannot use the {kind} '{name}'.", cause);
    }
}
