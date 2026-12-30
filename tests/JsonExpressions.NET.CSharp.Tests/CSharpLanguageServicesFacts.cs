using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using JsonExpressions.NET.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class CSharpLanguageServicesFacts : LanguageServicesFacts<
    CSharpExpressionLanguage,
    CSharpExpressionLanguageOptions,
    CSharpExpressionLanguageBuilder>
{
    protected override string DisplayName => "C#";

    protected override LanguageTexts Texts => CSharpTexts.Facts;

    protected override Type Extensions => typeof(CSharpExpressionServiceCollectionExtensions);

    protected override IServiceCollection Add(IServiceCollection services)
    {
        return services.AddCSharpExpressions();
    }

    protected override IServiceCollection Add(
        IServiceCollection services,
        Action<CSharpExpressionLanguageOptions> configureOptions)
    {
        return services.AddCSharpExpressions(configureOptions);
    }

    protected override IServiceCollection Add(
        IServiceCollection services,
        Action<IServiceProvider, CSharpExpressionLanguageBuilder> configureBuilder)
    {
        return services.AddCSharpExpressions(configureBuilder);
    }

    protected override IServiceCollection Add(
        IServiceCollection services,
        Action<CSharpExpressionLanguageOptions> configureOptions,
        Action<IServiceProvider, CSharpExpressionLanguageBuilder> configureBuilder)
    {
        return services.AddCSharpExpressions(configureOptions, configureBuilder);
    }

    protected override void SetMaxResultLength(CSharpExpressionLanguageOptions options, int maxResultLength)
    {
        options.MaxResultLength = maxResultLength;
    }

    // The methods build the language with its builder, so they warn an app that is trimmed or compiled ahead of
    // time in the words of the builder.
    [Fact]
    public void Extensions_EveryPublicMethod_HasTheRequiresAttributesOfTheBuilder()
    {
        ConstructorInfo builder = typeof(CSharpExpressionLanguageBuilder).GetConstructor([])!;

        Assert.All(
            Extensions.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly),
            method =>
            {
                Assert.Equal(
                    builder.GetCustomAttribute<RequiresDynamicCodeAttribute>()!.Message,
                    method.GetCustomAttribute<RequiresDynamicCodeAttribute>()?.Message);
                Assert.Equal(
                    builder.GetCustomAttribute<RequiresUnreferencedCodeAttribute>()!.Message,
                    method.GetCustomAttribute<RequiresUnreferencedCodeAttribute>()?.Message);
            });
    }
}
