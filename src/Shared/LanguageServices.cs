using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JsonExpressions.NET.Shared;

/// <summary>
/// Adds the language of a package to the services of an app.
/// </summary>
internal static class LanguageServices
{
    /// <summary>
    /// Adds the language and its evaluators. Several calls build one language, with what all of them configure.
    /// </summary>
    public static IServiceCollection Add<
        TLanguage,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TOptions,
        TBuilder>(
        IServiceCollection services,
        Action<TOptions>? configureOptions,
        Action<IServiceProvider, TBuilder>? configureBuilder,
        Func<TOptions, TBuilder> createBuilder)
        where TLanguage : class, IExpressionLanguage
        where TOptions : class
        where TBuilder : class, IExpressionLanguageBuilder
    {
        ArgumentNullException.ThrowIfNull(services);

        if (configureOptions is not null)
        {
            services.Configure(configureOptions);
        }

        if (configureBuilder is not null)
        {
            services.AddSingleton(new BuilderConfiguration<TBuilder>(configureBuilder));
        }

        return services.AddJsonExpressions(serviceProvider =>
        {
            TBuilder builder = createBuilder(serviceProvider.GetRequiredService<IOptions<TOptions>>().Value);

            foreach (BuilderConfiguration<TBuilder> builderConfiguration
                in serviceProvider.GetServices<BuilderConfiguration<TBuilder>>())
            {
                builderConfiguration.Configure(serviceProvider, builder);
            }

            return (TLanguage)builder.Build();
        });
    }

    // A type of its own, so that the services never mix these up with a delegate that the app added.
    private sealed record BuilderConfiguration<TBuilder>(Action<IServiceProvider, TBuilder> Configure);
}
