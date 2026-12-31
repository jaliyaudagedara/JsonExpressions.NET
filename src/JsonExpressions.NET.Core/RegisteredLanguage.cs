using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET;

internal sealed class RegisteredLanguage<TLanguage> : IRegisteredLanguage
    where TLanguage : IExpressionLanguage
{
    public string TypeName => typeof(TLanguage).Name;

    public JsonExpressionEvaluator GetEvaluator(IServiceProvider services)
    {
        return services.GetRequiredService<JsonExpressionEvaluator<TLanguage>>();
    }
}
