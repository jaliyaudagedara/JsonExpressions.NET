using System.Globalization;
using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.CSharp.Models;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.CSharp;

/// <summary>
/// Functions that every expression can call: a lambda, a method of this app, and text.
/// </summary>
internal static class FunctionsSample
{
    private const string CalculateLineTotalText =
        """
        (JsonExpressionValue item, decimal taxRate) =>
        {
            decimal net = item.price * item.quantity;
            return RoundMoney(net * (1 + taxRate));
        }
        """;

    // Create the language once and reuse it.
    private static readonly CSharpExpressionLanguage _language = new CSharpExpressionLanguageBuilder()
        .AddFunctions("GetToday", () => DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
        .AddFunctions("RoundMoney", (decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero))
        .AddFunctions("CalculateLineTotal", CalculateLineTotalText)
        .AddFunctions("Summarize", Summarize)

        // Data comes in as JsonExpressionValue. To<T>() gives it as a class of this app.
        .AddFunctions(
            "CalculateTotal",
            (JsonExpressionValue items) => items.To<LineItem[]>().Sum(item => item.Price * item.Quantity))

        // An anonymous type isn't public, so the return type is object.
        .AddFunctions(
            "CreateContact",
            object (string name, string email) => new
            {
                name,
                email,
            })
        .Build();

    private static readonly JsonExpressionEvaluator _evaluator = new(_language);

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext()
        .WithNode("taxRate", 0.15);

    public static void Run()
    {
        OutputHelpers.Heading("Functions: called from expressions");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "date": "${{ GetToday() }}",
                "thirdOfPrice": "${{ RoundMoney(order.items[0].price / 3) }}",
                "firstLine": "${{ CalculateLineTotal(order.items[0], taxRate) }}",
                "total": "${{ CalculateTotal(order.items) }}",
                "summary": "${{
                    Summarize(
                        order.placedAt,
                        order.items.Sum(item => item.price * item.quantity))
                }}",
                "contact": "${{ CreateContact(customer.name, customer.email) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static OrderSummary Summarize(JsonExpressionValue placedAt, decimal total)
    {
        string placedOn = placedAt.To<DateTimeOffset>().ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

        return new OrderSummary(placedOn, total);
    }
}
