using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples;

/// <summary>
/// How to write a marker, and what it gives.
/// </summary>
internal static class SyntaxSample
{
    private static readonly JsonExpressionEvaluator _evaluator = new(new JavaScriptExpressionLanguage());

    private static readonly ExpressionContext _context = ShopData.CreateContext();

    public static void Run()
    {
        KeepOrLoseTheType();
        WriteSeveralLines();
    }

    private static void KeepOrLoseTheType()
    {
        OutputHelpers.Heading("A marker on its own keeps the type, text around it gives a string");
        OutputHelpers.Print(_evaluator.EvaluateJson(
            """
            {
                "onItsOwn": "${{ order.items.length }}",
                "withText": "Items: ${{ order.items.length }}",
                "unchanged": "${HOME}"
            }
            """,
            _context));
    }

    // JSON text cannot hold a raw line break inside a string, so a longer expression is set from C#.
    private static void WriteSeveralLines()
    {
        OutputHelpers.Heading("An expression over several lines");
        JsonObject shipping = new()
        {
            ["shipping"] = """
                ${{
                    const subtotal = order.items.reduce((sum, item) => sum + item.price * item.quantity, 0);

                    subtotal >= store.freeShippingOver ? 0 : store.shippingFee
                }}
                """,
        };
        OutputHelpers.Print(_evaluator.EvaluateNode(shipping, _context));
    }
}
