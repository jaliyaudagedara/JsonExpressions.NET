namespace JsonExpressions.NET.Shared;

/// <summary>
/// The messages that all languages share.
/// </summary>
internal static class LanguageMessages
{
    public const string FunctionKind = "function";

    public const string LibraryKind = "library";

    public const string FunctionHasNoText = "The function has no text.";

    public const string LibraryIsNull = "The library is null.";

    /// <summary>
    /// What is wrong with a function as the result or inside it, to say after "The result is" or "The result holds".
    /// </summary>
    public const string FunctionProblem = "a function, which cannot be written as JSON. Add () to call it.";

    public static string NameNotValid(string name)
    {
        return $"'{name}' is not a valid name. Use an ASCII letter or '_', followed by ASCII letters, digits or "
            + "'_'.";
    }

    public static string NameReserved(string language, string name)
    {
        return $"The name '{name}' is reserved in {language}.";
    }

    public static string NameTakenInLanguage(string takenByKind, string name)
    {
        return $"A {takenByKind} of the language that the builder started from has the name '{name}'. Give the new "
            + "one another name.";
    }

    public static string NameTakenInBuilder(string kind, string takenByKind, string name)
    {
        string ending = kind == takenByKind ? "twice" : "too";

        return $"The builder has a {takenByKind} with the name '{name}' {ending}. Give one of them another name.";
    }

    public static string BuilderHasBuilt(string builderName)
    {
        return "The builder has built its language, so nothing more can be added to it. Start a new builder from "
            + $"that language, as in new {builderName}(language).";
    }

    public static string VariableHasNameOf(string kind, string name)
    {
        return $"The variable '{name}' has the name of a {kind} of the language. Give the variable another name.";
    }

    public static string ResultTooLong(int maxLength)
    {
        return $"The result is longer than the limit of {maxLength} characters of JSON.";
    }
}
