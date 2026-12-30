using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.CSharp;

/// <summary>
/// How to write a marker, what it gives, how to read variables, and how to find a marker.
/// </summary>
internal static class SyntaxSample
{
    private static readonly JsonExpressionEvaluator _evaluator = new(new CSharpExpressionLanguage());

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
                "onItsOwn": "${{ order.items.Count() }}",
                "withText": "Items: ${{ order.items.Count() }}",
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
                    decimal subtotal = order.items.Sum(item => item.price * item.quantity);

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
                "hasSeveral": "${{ order.items.Any(item => item.quantity > 1) }}",
                "over5": "${{
                    order.items
                        .Where(item => item.price > 5)
                        .Select(item => item.name)
                }}",
                "byName": "${{
                    order.items
                        .OrderBy(item => item.name)
                        .Select(item => new
                        {
                            item.sku,
                            item.name
                        })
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
