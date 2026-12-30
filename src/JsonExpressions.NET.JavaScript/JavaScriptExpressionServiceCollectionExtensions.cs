using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET;

/// <summary>
/// Adds JavaScript expressions to the services of an app.
/// </summary>
public static class JavaScriptExpressionServiceCollectionExtensions
{
    /// <summary>
    /// Adds a <see cref="JsonExpressionEvaluator"/> for JavaScript expressions, as a singleton.
    /// </summary>
    /// <remarks>
    /// With more than one language, ask for a <see cref="JsonExpressionEvaluator{TLanguage}"/>.
    /// </remarks>
    /// <param name="services">The services of the app.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddJavaScriptExpressions(this IServiceCollection services)
    {
        return Add(services, configureOptions: null, configureBuilder: null);
    }

    /// <summary>
    /// Adds JavaScript expressions with options.
    /// </summary>
    /// <param name="services">The services of the app.</param>
    /// <param name="configureOptions">Sets the options.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static IServiceCollection AddJavaScriptExpressions(
        this IServiceCollection services,
        Action<JavaScriptExpressionLanguageOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(configureOptions);

        return Add(services, configureOptions, configureBuilder: null);
    }

    /// <summary>
    /// Adds JavaScript expressions with functions and libraries.
    /// </summary>
    /// <param name="services">The services of the app.</param>
    /// <param name="configureBuilder">Adds functions and libraries. It runs once. Use only singletons in it.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static IServiceCollection AddJavaScriptExpressions(
        this IServiceCollection services,
        Action<IServiceProvider, JavaScriptExpressionLanguageBuilder> configureBuilder)
    {
        ArgumentNullException.ThrowIfNull(configureBuilder);

        return Add(services, configureOptions: null, configureBuilder);
    }

    /// <summary>
    /// Adds JavaScript expressions with options, functions and libraries.
    /// </summary>
    /// <param name="services">The services of the app.</param>
    /// <param name="configureOptions">Sets the options.</param>
    /// <param name="configureBuilder">Adds functions and libraries. It runs once. Use only singletons in it.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static IServiceCollection AddJavaScriptExpressions(
        this IServiceCollection services,
        Action<JavaScriptExpressionLanguageOptions> configureOptions,
        Action<IServiceProvider, JavaScriptExpressionLanguageBuilder> configureBuilder)
    {
        ArgumentNullException.ThrowIfNull(configureOptions);
        ArgumentNullException.ThrowIfNull(configureBuilder);

        return Add(services, configureOptions, configureBuilder);
    }

    private static IServiceCollection Add(
        IServiceCollection services,
        Action<JavaScriptExpressionLanguageOptions>? configureOptions,
        Action<IServiceProvider, JavaScriptExpressionLanguageBuilder>? configureBuilder)
    {
        return LanguageServices.Add<
            JavaScriptExpressionLanguage,
            JavaScriptExpressionLanguageOptions,
            JavaScriptExpressionLanguageBuilder>(
            services,
            configureOptions,
            configureBuilder,
            static options => new JavaScriptExpressionLanguageBuilder(options));
    }
}
