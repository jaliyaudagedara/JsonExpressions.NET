using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class JavaScriptLanguageFacts : LanguageFacts<JavaScriptLibrary>
{
    protected override string DisplayName => "JavaScript";

    protected override LanguageTexts Texts => JavaScriptTexts.Facts;

    protected override JavaScriptLibrary ShopLibrary => JavaScriptLibrary.FromText(JavaScriptTexts.ShopLibrary);

    protected override JavaScriptLibrary BrokenLibrary => JavaScriptLibrary.FromText(SharedFacts.BrokenText);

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

    protected override IExpressionLanguage Build(LanguageCode<JavaScriptLibrary> code)
    {
        return new JavaScriptExpressionLanguageBuilder()
            .AddFunctions(code.Functions)
            .AddLibraries(code.Libraries)
            .Build();
    }
}
