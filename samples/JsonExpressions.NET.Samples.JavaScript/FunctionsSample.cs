using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// Functions that every expression can call.
/// </summary>
internal static class FunctionsSample
{
    private const string CalculateLineTotalText =
        """
        (item, taxRate) => {
            const net = item.price * item.quantity;
            return roundMoney(net * (1 + taxRate));
        }
        """;

    private const string SummarizeText =
        """
        (placedAt, total) => ({
            placedOn: new Date(placedAt).toISOString().slice(0, 10),
            total
        })
        """;

    private const string CreateContactText =
        """
        (name, email) => ({
            name,
            email
        })
        """;

    // Create the language once and reuse it.
    private static readonly JavaScriptExpressionLanguage _language = new JavaScriptExpressionLanguageBuilder()
        .AddFunctions("getToday", "() => new Date().toISOString().slice(0, 10)")
        .AddFunctions("roundMoney", "value => Math.round(value * 100) / 100")
        .AddFunctions("calculateLineTotal", CalculateLineTotalText)
        .AddFunctions("summarize", SummarizeText)
        .AddFunctions("calculateTotal", "items => items.reduce((sum, item) => sum + item.price * item.quantity, 0)")
        .AddFunctions("createContact", CreateContactText)
        .Build();

    private static readonly JsonExpressionEvaluator _evaluator = new(_language);

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext()
        .WithNode("taxRate", 0.15);

    public static void Run()
    {
        OutputHelpers.Heading("Functions: called from expressions");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "date": "${{ getToday() }}",
                "thirdOfPrice": "${{ roundMoney(order.items[0].price / 3) }}",
                "firstLine": "${{ calculateLineTotal(order.items[0], taxRate) }}",
                "total": "${{ calculateTotal(order.items) }}",
                "summary": "${{
                    summarize(
                        order.placedAt,
                        order.items.reduce((sum, item) => sum + item.price * item.quantity, 0))
                }}",
                "contact": "${{ createContact(customer.name, customer.email) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }
}
