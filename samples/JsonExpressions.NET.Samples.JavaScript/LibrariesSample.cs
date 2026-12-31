using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// A library file that every expression can use.
/// </summary>
internal static class LibrariesSample
{
    private static readonly JavaScriptLibrary _parcels = JavaScriptLibrary.FromFile(
        Path.Combine(AppContext.BaseDirectory, "Libraries", "parcels.js"));

    // Create the language once and reuse it.
    private static readonly JavaScriptExpressionLanguage _language = new JavaScriptExpressionLanguageBuilder()
        .AddLibraries("parcels", _parcels)
        .Build();

    private static readonly JsonExpressionEvaluator _evaluator = new(_language);

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        OutputHelpers.Heading("Libraries: a library file");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "parcelCount": "${{
                    parcels.count(order.items.reduce((sum, item) => sum + item.quantity, 0))
                }}",
                "label": "${{ parcels.createLabel(order.id, customer.name) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }
}
