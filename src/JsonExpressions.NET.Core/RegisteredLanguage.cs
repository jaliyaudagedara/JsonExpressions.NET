using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET;

/// <summary>
/// A language that the services have, whatever its type.
/// </summary>
internal abstract class RegisteredLanguage
{
    public abstract string TypeName { get; }

    public abstract JsonExpressionEvaluator GetEvaluator(IServiceProvider services);
}

internal sealed class RegisteredLanguage<TLanguage> : RegisteredLanguage
    where TLanguage : IExpressionLanguage
{
    public override string TypeName => typeof(TLanguage).Name;

    public override JsonExpressionEvaluator GetEvaluator(IServiceProvider services)
    {
        return services.GetRequiredService<JsonExpressionEvaluator<TLanguage>>();
    }
}
