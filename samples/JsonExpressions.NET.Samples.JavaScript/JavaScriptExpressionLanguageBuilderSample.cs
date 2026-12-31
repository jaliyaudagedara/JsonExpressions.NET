using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// A builder: options, functions and a library in one language, a function that is added while the app runs, and
/// several functions at once.
/// </summary>
internal static class JavaScriptExpressionLanguageBuilderSample
{
    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        JavaScriptExpressionLanguage language = BuildALanguage();
        AddAFunctionLater(language);
        AddSeveralFunctionsAtOnce(language);
    }

    private static JavaScriptExpressionLanguage BuildALanguage()
    {
        OutputHelpers.Heading("Build: options, functions and a library in one language");

        // The options say how expressions run.
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
        };
        JavaScriptLibrary parcels = JavaScriptLibrary.FromFile(
            Path.Combine(AppContext.BaseDirectory, "Libraries", "parcels.js"));

        // The builder adds what expressions can use.
        JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder(options)
            .AddFunctions("roundMoney", "value => Math.round(value * 100) / 100")
            .AddLibraries("parcels", parcels)
            .Build();
        JsonExpressionEvaluator evaluator = new(language);
        JsonNode? result = evaluator.EvaluateJson("""
            {
                "thirdOfPrice": "${{ roundMoney(order.items[0].price / 3) }}",
                "parcelCount": "${{
                    parcels.count(order.items.reduce((sum, item) => sum + item.quantity, 0))
                }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);

        return language;
    }

    private static void AddAFunctionLater(JavaScriptExpressionLanguage language)
    {
        OutputHelpers.Heading("A function that is added while the app runs");

        // A language never changes. A new builder from it gives a second language.
        JavaScriptExpressionLanguage discountLanguage = new JavaScriptExpressionLanguageBuilder(language)
            .AddFunctions("calculateDiscount", "total => total >= 20 ? roundMoney(total * 0.1) : 0")
            .Build();
        JsonExpressionEvaluator discountEvaluator = new(discountLanguage);
        JsonNode? result = discountEvaluator.EvaluateJson("""
            {
                "discount": "${{ calculateDiscount(order.items[0].price * order.items[0].quantity) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void AddSeveralFunctionsAtOnce(JavaScriptExpressionLanguage language)
    {
        OutputHelpers.Heading("Several functions at once");
        Dictionary<string, string> functions = new()
        {
            ["calculateSubtotal"] =
                "items => roundMoney(items.reduce((sum, item) => sum + item.price * item.quantity, 0))",
            ["countItems"] = "items => items.reduce((sum, item) => sum + item.quantity, 0)",
        };
        JavaScriptExpressionLanguage orderLanguage = new JavaScriptExpressionLanguageBuilder(language)
            .AddFunctions(functions)
            .Build();
        JsonExpressionEvaluator orderEvaluator = new(orderLanguage);
        JsonNode? result = orderEvaluator.EvaluateJson("""
            {
                "subtotal": "${{ calculateSubtotal(order.items) }}",
                "itemCount": "${{ countItems(order.items) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }
}
