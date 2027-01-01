using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class CSharpLanguageBuilderFacts
    : LanguageBuilderFacts<CSharpExpressionLanguage, CSharpExpressionLanguageBuilder, Type>
{
    protected override string DisplayName => "C#";

    protected override LanguageTexts Texts => CSharpTexts.Facts;

    protected override Type ShopLibrary => typeof(ShopLibrary);

    protected override Type BrokenLibrary => typeof(List<>);

    protected override IReadOnlyList<string> BuilderMembersOfThisLanguageOnly =>
    [
        "Language:ExpressionLanguageBuilder AddFunctions(String name, Delegate function)",
        "Language:ExpressionLanguageBuilder AddLibraries(IReadOnlyDictionary<String, Type> libraries)",
        "Language:ExpressionLanguageBuilder AddLibraries(String name, Type library)",
        "Language:ExpressionLanguageBuilder AddReferences(IEnumerable<Assembly> references)",
        "Language:ExpressionLanguageBuilder AddUsings(IEnumerable<String> usings)",
    ];

    protected override CSharpExpressionLanguageBuilder Start(int? maxResultLength = null)
    {
        CSharpExpressionLanguageOptions options = new();

        if (maxResultLength is int length)
        {
            options.MaxResultLength = length;
        }

        return new CSharpExpressionLanguageBuilder(options);
    }

    protected override CSharpExpressionLanguageBuilder StartFrom(CSharpExpressionLanguage language)
    {
        return new CSharpExpressionLanguageBuilder(language);
    }

    protected override CSharpExpressionLanguageBuilder AddLibraries(
        CSharpExpressionLanguageBuilder builder,
        string name,
        Type library)
    {
        return builder
            .AddLibraries(name, library);
    }

    protected override CSharpExpressionLanguageBuilder AddLibraries(
        CSharpExpressionLanguageBuilder builder,
        IReadOnlyDictionary<string, Type> libraries)
    {
        return builder
            .AddLibraries(libraries);
    }

    protected override object CreateArgument(Type type)
    {
        return type == typeof(Delegate) ? () => 1 : base.CreateArgument(type);
    }
}
