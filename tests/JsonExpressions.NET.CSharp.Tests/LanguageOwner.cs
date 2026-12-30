namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// An object of the app that a function of a language reads, and that has the language.
/// </summary>
internal sealed class LanguageOwner
{
    public CSharpExpressionLanguage? Language { get; set; }

    public int Lookup()
    {
        return Language is null ? 0 : 1;
    }
}
