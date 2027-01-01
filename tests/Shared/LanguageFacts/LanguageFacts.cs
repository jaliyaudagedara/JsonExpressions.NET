using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// What every expression language must do in the same way. A language's test project derives one class from it, and so
/// runs every fact for that language.
/// </summary>
/// <remarks>
/// The expressions are valid in every language, such as <c>order.items[0].price</c>. What a language does in its own
/// way, such as its arithmetic, is tested in its own project.
/// </remarks>
public abstract partial class LanguageFacts<TLibrary>
{
    /// <summary>
    /// Gets the name of the language as its messages write it, such as <c>C#</c>.
    /// </summary>
    protected abstract string DisplayName { get; }

    /// <summary>
    /// Gets the functions of the facts, written in the language.
    /// </summary>
    protected abstract LanguageTexts Texts { get; }

    /// <summary>
    /// Gets a library that has one function, <c>twice</c>, of one number that gives two times that number.
    /// </summary>
    protected abstract TLibrary ShopLibrary { get; }

    /// <summary>
    /// Gets a library that the language cannot use.
    /// </summary>
    protected abstract TLibrary BrokenLibrary { get; }

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    private static LanguageCode<TLibrary> NoCode { get; } = new();

    /// <summary>
    /// Creates a language whose expressions can call the functions and use the libraries of
    /// <paramref name="languageCode"/>.
    /// </summary>
    protected abstract IExpressionLanguage Build(LanguageCode<TLibrary> languageCode);

    private LanguageCode<TLibrary> WithShop(string name = "shop")
    {
        return NoCode
            .WithLibraries(name, ShopLibrary);
    }

    // Gives the result of one expression, written without its marker, as JSON text.
    private string Evaluate(
        string expression,
        ExpressionContext? expressionContext = null,
        LanguageCode<TLibrary>? languageCode = null)
    {
        return EvaluateString("${{ " + expression + " }}", expressionContext, languageCode)?.ToJsonString() ?? "null";
    }

    private JsonNode? EvaluateString(
        string value,
        ExpressionContext? expressionContext = null,
        LanguageCode<TLibrary>? languageCode = null)
    {
        return CreateEvaluator(languageCode).EvaluateString(
            value,
            expressionContext ?? new ExpressionContext(),
            TestToken);
    }

    private JsonNode? EvaluateJson(
        string json,
        ExpressionContext? expressionContext = null,
        LanguageCode<TLibrary>? languageCode = null)
    {
        return CreateEvaluator(languageCode).EvaluateJson(
            json,
            expressionContext ?? new ExpressionContext(),
            TestToken);
    }

    private JsonExpressionException EvaluateExpectingFailure(string expression, ExpressionContext expressionContext)
    {
        return Assert.Throws<JsonExpressionException>(() => Evaluate(expression, expressionContext));
    }

    private Exception BuildExpectingRefused(string kind, string name, LanguageCode<TLibrary> languageCode)
    {
        return SharedFacts.ExpectRefused(DisplayName, kind, name, () => Build(languageCode));
    }

    private JsonExpressionEvaluator CreateEvaluator(LanguageCode<TLibrary>? languageCode = null)
    {
        return new JsonExpressionEvaluator(Build(languageCode ?? NoCode));
    }
}
