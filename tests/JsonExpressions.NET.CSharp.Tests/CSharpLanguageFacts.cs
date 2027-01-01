using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class CSharpLanguageFacts : LanguageFacts<Type>
{
    protected override string DisplayName => "C#";

    protected override LanguageTexts Texts => CSharpTexts.Facts;

    protected override Type ShopLibrary => typeof(ShopLibrary);

    [Theory]
    [MemberData(nameof(CSharpSnippets.All), MemberType = typeof(CSharpSnippets))]
    public void FindExpressionEnd_Snippet_FindsTheEndAfterIt(string code)
    {
        AssertEndIsFound(code);
    }

    [Theory]
    [MemberData(nameof(CSharpSnippets.All), MemberType = typeof(CSharpSnippets))]
    public void Evaluate_Snippet_GivesTheSameHoweverItIsWrittenOrSaved(string code)
    {
        AssertSameHoweverWrittenOrSaved(code);
    }

    [Theory]
    [MemberData(nameof(CSharpSnippets.Parts), MemberType = typeof(CSharpSnippets))]
    public void Evaluate_SnippetBeforeEachOther_GivesTheSameHoweverItIsWrittenOrSaved(string code)
    {
        Assert.All(CSharpSnippets.Parts, other => AssertSameHoweverWrittenOrSaved($"{code} + {other.Data}"));
    }

    protected override IExpressionLanguage Build(LanguageCode<Type> languageCode)
    {
        return new CSharpExpressionLanguageBuilder()
            .AddFunctions(languageCode.Functions)
            .AddLibraries(languageCode.Libraries)
            .Build();
    }
}
