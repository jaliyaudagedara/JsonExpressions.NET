using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace JsonExpressions.NET;

/// <summary>
/// Adds an expression language to the services of an app.
/// </summary>
public static class JsonExpressionServiceCollectionExtensions
{
    /// <summary>
    /// Adds a language of your own, with a <see cref="JsonExpressionEvaluator"/> and a
    /// <see cref="JsonExpressionEvaluator{TLanguage}"/>, as singletons.
    /// </summary>
    /// <remarks>
    /// With more than one language, ask for the <see cref="JsonExpressionEvaluator{TLanguage}"/> of each. To customize
    /// the options of the evaluator, configure <see cref="JsonExpressionEvaluatorOptions"/>.
    /// </remarks>
    /// <typeparam name="TLanguage">Your class, not <see cref="IExpressionLanguage"/>.</typeparam>
    /// <param name="services">The services of the app.</param>
    /// <param name="createLanguage">
    /// Creates the language, once, when it is first needed. Use only singletons in it. It is not used if the services
    /// already have this language.
    /// </param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <typeparamref name="TLanguage"/> is <see cref="IExpressionLanguage"/>.
    /// </exception>
    public static IServiceCollection AddJsonExpressions<TLanguage>(
        this IServiceCollection services,
        Func<IServiceProvider, TLanguage> createLanguage)
        where TLanguage : class, IExpressionLanguage
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(createLanguage);

        if (typeof(TLanguage) == typeof(IExpressionLanguage))
        {
            throw new ArgumentException(
                $"{nameof(AddJsonExpressions)} needs the type of the language, as in "
                + $"{nameof(AddJsonExpressions)}<MyLanguage>(...), not {nameof(IExpressionLanguage)}.",
                nameof(createLanguage));
        }

        services.AddOptions();
        services.TryAddSingleton(createLanguage);
        services.TryAddSingleton(static serviceProvider => new JsonExpressionEvaluator<TLanguage>(
            serviceProvider.GetRequiredService<TLanguage>(),
            serviceProvider.GetRequiredService<IOptions<JsonExpressionEvaluatorOptions>>().Value));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IRegisteredLanguage, RegisteredLanguage<TLanguage>>(
            static _ => new RegisteredLanguage<TLanguage>()));
        services.TryAddSingleton(GetEvaluatorOfTheOnlyLanguage);

        return services;
    }

    private static JsonExpressionEvaluator GetEvaluatorOfTheOnlyLanguage(IServiceProvider serviceProvider)
    {
        IRegisteredLanguage[] languages = [.. serviceProvider.GetServices<IRegisteredLanguage>()];

        if (languages.Length == 1)
        {
            return languages[0].GetEvaluator(serviceProvider);
        }

        IEnumerable<string> evaluators = languages
            .Select(language => $"{nameof(JsonExpressionEvaluator)}<{language.TypeName}>");

        throw new InvalidOperationException(
            $"{nameof(JsonExpressionEvaluator)} cannot choose between the {languages.Length} languages that the "
            + $"services have. Ask for the evaluator of one language: {string.Join(" or ", evaluators)}.");
    }
}
