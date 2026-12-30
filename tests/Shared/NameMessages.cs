namespace JsonExpressions.NET.Tests;

/// <summary>
/// The one rule for every name, in the words that the context and every language use for it.
/// </summary>
internal static class NameMessages
{
    public static string NotValid(string name)
    {
        return $"'{name}' is not a valid name. Use an ASCII letter or '_', followed by ASCII letters, digits or '_'.";
    }
}
