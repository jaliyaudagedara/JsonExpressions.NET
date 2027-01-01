using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class JavaScriptLanguageBuilderFacts
    : LanguageBuilderFacts<JavaScriptExpressionLanguage, JavaScriptExpressionLanguageBuilder, JavaScriptLibrary>
{
    protected override string DisplayName => "JavaScript";

    protected override LanguageTexts Texts => JavaScriptTexts.Facts;

    protected override IReadOnlyList<string> BuilderMembersOfThisLanguageOnly =>
    [
        "Language:ExpressionLanguageBuilder AddLibraries(IReadOnlyDictionary<String, Language:Library> libraries)",
        "Language:ExpressionLanguageBuilder AddLibraries(String name, Language:Library library)",
    ];

    protected override JavaScriptLibrary ShopLibrary => JavaScriptLibrary.FromText(JavaScriptTexts.ShopLibrary);

    protected override JavaScriptLibrary BrokenLibrary => JavaScriptLibrary.FromText(SharedFacts.BrokenText);

    protected override JavaScriptExpressionLanguageBuilder Start(int? maxResultLength = null)
    {
        JavaScriptExpressionLanguageOptions options = new();

        if (maxResultLength is int length)
        {
            options.MaxResultLength = length;
        }

        return new JavaScriptExpressionLanguageBuilder(options);
    }

    protected override JavaScriptExpressionLanguageBuilder StartFrom(JavaScriptExpressionLanguage language)
    {
        return new JavaScriptExpressionLanguageBuilder(language);
    }

    protected override JavaScriptExpressionLanguageBuilder AddLibraries(
        JavaScriptExpressionLanguageBuilder builder,
        string name,
        JavaScriptLibrary library)
    {
        return builder
            .AddLibraries(name, library);
    }

    protected override JavaScriptExpressionLanguageBuilder AddLibraries(
        JavaScriptExpressionLanguageBuilder builder,
        IReadOnlyDictionary<string, JavaScriptLibrary> libraries)
    {
        return builder
            .AddLibraries(libraries);
    }

    protected override JavaScriptExpressionLanguageBuilder AddFunctionsWithOwnMethod(
        JavaScriptExpressionLanguageBuilder builder,
        string name,
        string text)
    {
        return builder
            .AddFunctions(name, text);
    }

    protected override JavaScriptExpressionLanguageBuilder AddFunctionsWithOwnMethod(
        JavaScriptExpressionLanguageBuilder builder,
        IReadOnlyDictionary<string, string> functions)
    {
        return builder
            .AddFunctions(functions);
    }

    protected override JavaScriptExpressionLanguage BuildWithOwnMethod(JavaScriptExpressionLanguageBuilder builder)
    {
        return builder.Build();
    }
}
