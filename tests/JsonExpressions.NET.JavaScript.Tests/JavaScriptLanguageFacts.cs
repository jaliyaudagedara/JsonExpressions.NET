using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class JavaScriptLanguageFacts : LanguageFacts<JavaScriptLibrary>
{
    protected override string DisplayName => "JavaScript";

    protected override LanguageTexts Texts => JavaScriptTexts.Facts;

    protected override JavaScriptLibrary ShopLibrary => JavaScriptLibrary.FromText(JavaScriptTexts.ShopLibrary);

    [Theory]
    [MemberData(nameof(JavaScriptSnippets.All), MemberType = typeof(JavaScriptSnippets))]
    public void FindExpressionEnd_Snippet_FindsTheEndAfterIt(string code)
    {
        AssertEndIsFound(code);
    }

    [Theory]
    [MemberData(nameof(JavaScriptSnippets.All), MemberType = typeof(JavaScriptSnippets))]
    public void Evaluate_Snippet_GivesTheSameHoweverItIsWrittenOrSaved(string code)
    {
        AssertSameHoweverWrittenOrSaved(code);
    }

    [Theory]
    [MemberData(nameof(JavaScriptSnippets.FollowJsonOnOneLine), MemberType = typeof(JavaScriptSnippets))]
    public void Evaluate_SnippetThatIsValidJsonOnOneLine_FollowsJsonThereAndIsTheSameOtherwise(string code)
    {
        AssertSameHoweverWrittenOrSaved(code, followsJsonOnOneLine: true);
    }

    [Theory]
    [MemberData(nameof(JavaScriptSnippets.Parts), MemberType = typeof(JavaScriptSnippets))]
    public void Evaluate_SnippetBeforeEachOther_GivesTheSameHoweverItIsWrittenOrSaved(string code)
    {
        Assert.All(JavaScriptSnippets.Parts, other => AssertSameHoweverWrittenOrSaved($"{code} + {other.Data}"));
    }

    protected override IExpressionLanguage Build(LanguageCode<JavaScriptLibrary> languageCode)
    {
        return new JavaScriptExpressionLanguageBuilder()
            .AddFunctions(languageCode.Functions)
            .AddLibraries(languageCode.Libraries)
            .Build();
    }
}
