using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET;

/// <summary>
/// A language that the services have, whatever its type.
/// </summary>
internal interface IRegisteredLanguage
{
    string TypeName { get; }

    JsonExpressionEvaluator GetEvaluator(IServiceProvider services);
}

internal sealed class RegisteredLanguage<TLanguage> : IRegisteredLanguage
    where TLanguage : IExpressionLanguage
{
    public string TypeName => typeof(TLanguage).Name;

    public JsonExpressionEvaluator GetEvaluator(IServiceProvider services)
    {
        return services.GetRequiredService<JsonExpressionEvaluator<TLanguage>>();
    }
}
