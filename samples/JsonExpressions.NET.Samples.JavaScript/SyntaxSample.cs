using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// How to write a marker, what it gives, how to read variables, and how to find a marker.
/// </summary>
internal static class SyntaxSample
{
    private static readonly JsonExpressionEvaluator _evaluator = new(new JavaScriptExpressionLanguage());

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        KeepOrLoseTheType();
        WriteSeveralLines();
        ReadVariables();
        FindAMarker();
    }

    private static void KeepOrLoseTheType()
    {
        OutputHelpers.Heading("A marker on its own keeps the type, text around it gives a string");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "onItsOwn": "${{ order.items.length }}",
                "withText": "Items: ${{ order.items.length }}",
                "unchanged": "${HOME}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void WriteSeveralLines()
    {
        OutputHelpers.Heading("Several statements in one expression");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "shipping": "${{
                    // it's free over the limit
                    const subtotal = order.items.reduce(
                        (sum, item) => sum + item.price * item.quantity,
                        0);

                    return subtotal >= store.freeShippingOver ? 0 : store.shippingFee;
                }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void ReadVariables()
    {
        OutputHelpers.Heading("Filter and sort an array, and a default for a missing property");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "hasSeveral": "${{ order.items.some(item => item.quantity > 1) }}",
                "over5": "${{
                    order.items
                        .filter(item => item.price > 5)
                        .map(item => item.name)
                }}",
                "byName": "${{
                    order.items
                        .toSorted((a, b) => a.name.localeCompare(b.name))
                        .map(item => ({
                            sku: item.sku,
                            name: item.name
                        }))
                }}",
                "phone": "${{ customer.phone ?? "none" }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void FindAMarker()
    {
        OutputHelpers.Heading("ContainsExpression: does a string hold a marker?");
        string[] values =
        [
            "Hi ${{ customer.name }}",
            "Hi ${HOME}",
        ];

        foreach (string value in values)
        {
            bool containsExpression = JsonExpressionEvaluator.ContainsExpression(value);
            Console.WriteLine($"{value}: {containsExpression}");
        }
    }
}
