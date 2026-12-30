using System.Diagnostics.CodeAnalysis;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET;

/// <summary>
/// Adds C# expressions to the services of an app.
/// </summary>
public static class CSharpExpressionServiceCollectionExtensions
{
    /// <summary>
    /// Adds a <see cref="JsonExpressionEvaluator"/> for C# expressions, as a singleton.
    /// </summary>
    /// <remarks>
    /// With more than one language, ask for a <see cref="JsonExpressionEvaluator{TLanguage}"/>.
    /// </remarks>
    /// <param name="services">The services of the app.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    public static IServiceCollection AddCSharpExpressions(this IServiceCollection services)
    {
        return Add(services, configureOptions: null, configureBuilder: null);
    }

    /// <summary>
    /// Adds C# expressions with options.
    /// </summary>
    /// <param name="services">The services of the app.</param>
    /// <param name="configureOptions">Sets the options.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    public static IServiceCollection AddCSharpExpressions(
        this IServiceCollection services,
        Action<CSharpExpressionLanguageOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(configureOptions);

        return Add(services, configureOptions, configureBuilder: null);
    }

    /// <summary>
    /// Adds C# expressions with functions, libraries, references and usings.
    /// </summary>
    /// <param name="services">The services of the app.</param>
    /// <param name="configureBuilder">
    /// Adds functions, libraries, references and usings. It runs once. Use only singletons in it.
    /// </param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    public static IServiceCollection AddCSharpExpressions(
        this IServiceCollection services,
        Action<IServiceProvider, CSharpExpressionLanguageBuilder> configureBuilder)
    {
        ArgumentNullException.ThrowIfNull(configureBuilder);

        return Add(services, configureOptions: null, configureBuilder);
    }

    /// <summary>
    /// Adds C# expressions with options, functions, libraries, references and usings.
    /// </summary>
    /// <param name="services">The services of the app.</param>
    /// <param name="configureOptions">Sets the options.</param>
    /// <param name="configureBuilder">
    /// Adds functions, libraries, references and usings. It runs once. Use only singletons in it.
    /// </param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    public static IServiceCollection AddCSharpExpressions(
        this IServiceCollection services,
        Action<CSharpExpressionLanguageOptions> configureOptions,
        Action<IServiceProvider, CSharpExpressionLanguageBuilder> configureBuilder)
    {
        ArgumentNullException.ThrowIfNull(configureOptions);
        ArgumentNullException.ThrowIfNull(configureBuilder);

        return Add(services, configureOptions, configureBuilder);
    }

    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    private static IServiceCollection Add(
        IServiceCollection services,
        Action<CSharpExpressionLanguageOptions>? configureOptions,
        Action<IServiceProvider, CSharpExpressionLanguageBuilder>? configureBuilder)
    {
        return LanguageServices.Add<
            CSharpExpressionLanguage,
            CSharpExpressionLanguageOptions,
            CSharpExpressionLanguageBuilder>(
            services,
            configureOptions,
            configureBuilder,
            static options => new CSharpExpressionLanguageBuilder(options));
    }
}
