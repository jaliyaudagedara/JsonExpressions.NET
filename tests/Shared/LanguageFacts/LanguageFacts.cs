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
    /// Creates a language whose expressions can call the functions and use the libraries of <paramref name="code"/>.
    /// </summary>
    protected abstract IExpressionLanguage Build(LanguageCode<TLibrary> code);

    private LanguageCode<TLibrary> WithShop(string name = "shop")
    {
        return NoCode.WithLibraries(name, ShopLibrary);
    }

    // Gives the result of one expression, written without its marker, as JSON text.
    private string Evaluate(string expression, ExpressionContext? context = null, LanguageCode<TLibrary>? code = null)
    {
        return EvaluateString("${{ " + expression + " }}", context, code)?.ToJsonString() ?? "null";
    }

    private JsonNode? EvaluateString(
        string value,
        ExpressionContext? context = null,
        LanguageCode<TLibrary>? code = null)
    {
        return CreateEvaluator(code).EvaluateString(value, context ?? new ExpressionContext(), TestToken);
    }

    private JsonNode? EvaluateJson(
        string json,
        ExpressionContext? context = null,
        LanguageCode<TLibrary>? code = null)
    {
        return CreateEvaluator(code).EvaluateJson(json, context ?? new ExpressionContext(), TestToken);
    }

    private JsonExpressionException EvaluateExpectingFailure(string expression, ExpressionContext context)
    {
        return Assert.Throws<JsonExpressionException>(() => Evaluate(expression, context));
    }

    // The language checks its code when it is built. Every language names what it refuses in the same words, and
    // the inner exception, which is returned, has the cause.
    private Exception BuildExpectingRefused(string kind, string name, LanguageCode<TLibrary> code)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Build(code));

        Assert.Equal($"{DisplayName} cannot use the {kind} '{name}'.", exception.Message);
        Assert.NotNull(exception.InnerException);

        return exception.InnerException;
    }

    private JsonExpressionEvaluator CreateEvaluator(LanguageCode<TLibrary>? code = null)
    {
        return new JsonExpressionEvaluator(Build(code ?? NoCode));
    }
}
