namespace JsonExpressions.NET.Tests;

/// <summary>
/// What an app writes once to give its functions to the builder of every language.
/// </summary>
internal static class LanguageBuilderExtensions
{
    /// <summary>
    /// Adds the function <c>answer</c>, which gives the number 42.
    /// </summary>
    public static TBuilder AddAnswer<TBuilder>(this TBuilder builder, LanguageTexts languageTexts)
        where TBuilder : IExpressionLanguageBuilder
    {
        builder.AddFunctions("answer", languageTexts.Answer);

        return builder;
    }
}
