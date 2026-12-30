using JsonExpressions.NET.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class JavaScriptLanguageServicesFacts : LanguageServicesFacts<
    JavaScriptExpressionLanguage,
    JavaScriptExpressionLanguageOptions,
    JavaScriptExpressionLanguageBuilder>
{
    protected override string DisplayName => "JavaScript";

    protected override LanguageTexts Texts => JavaScriptTexts.Facts;

    protected override Type Extensions => typeof(JavaScriptExpressionServiceCollectionExtensions);

    protected override IServiceCollection Add(IServiceCollection services)
    {
        return services.AddJavaScriptExpressions();
    }

    protected override IServiceCollection Add(
        IServiceCollection services,
        Action<JavaScriptExpressionLanguageOptions> configureOptions)
    {
        return services.AddJavaScriptExpressions(configureOptions);
    }

    protected override IServiceCollection Add(
        IServiceCollection services,
        Action<IServiceProvider, JavaScriptExpressionLanguageBuilder> configureBuilder)
    {
        return services.AddJavaScriptExpressions(configureBuilder);
    }

    protected override IServiceCollection Add(
        IServiceCollection services,
        Action<JavaScriptExpressionLanguageOptions> configureOptions,
        Action<IServiceProvider, JavaScriptExpressionLanguageBuilder> configureBuilder)
    {
        return services.AddJavaScriptExpressions(configureOptions, configureBuilder);
    }

    protected override void SetMaxResultLength(JavaScriptExpressionLanguageOptions options, int maxResultLength)
    {
        options.MaxResultLength = maxResultLength;
    }
}
