namespace JsonExpressions.NET;

/// <summary>
/// A language that the services have, whatever its type.
/// </summary>
internal interface IRegisteredLanguage
{
    string TypeName { get; }

    JsonExpressionEvaluator GetEvaluator(IServiceProvider serviceProvider);
}
