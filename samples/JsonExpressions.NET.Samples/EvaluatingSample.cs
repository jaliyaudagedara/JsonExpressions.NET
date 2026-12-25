using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples;

/// <summary>
/// The three evaluate methods and cancellation.
/// </summary>
internal static class EvaluatingSample
{
    // Create one evaluator and reuse it: it is safe to use from several threads.
    private static readonly JsonExpressionEvaluator _evaluator = new(new JavaScriptExpressionLanguage());

    private static readonly ExpressionContext _context = ShopData.CreateContext();

    public static void Run()
    {
        EvaluateJsonText();
        EvaluateJsonNode();
        EvaluateOneString();
        Cancel();
    }

    private static void EvaluateJsonText()
    {
        OutputHelpers.Heading("EvaluateJson: JSON text");
        JsonNode? confirmation = _evaluator.EvaluateJson(
            """
            {
                "to": "${{ customer.email }}",
                "subject": "Hi ${{ customer.name }}, we have your order",
                "orderId": "${{ order.id }}",
                "subtotal": "${{ order.items.reduce((sum, item) => sum + item.price * item.quantity, 0) }}",
                "replyTo": "support@example.com"
            }
            """,
            _context);
        OutputHelpers.Print(confirmation);
    }

    private static void EvaluateJsonNode()
    {
        OutputHelpers.Heading("EvaluateNode: a JsonNode built in code");
        JsonObject webhook = new()
        {
            ["event"] = "order.placed",
            ["orderId"] = "${{ order.id }}",
            ["skus"] = "${{ order.items.map(item => item.sku) }}",
        };
        OutputHelpers.Print(_evaluator.EvaluateNode(webhook, _context));
    }

    private static void EvaluateOneString()
    {
        OutputHelpers.Heading("EvaluateString: one string");
        OutputHelpers.Print(_evaluator.EvaluateString("Items: ${{ order.items.length }}", _context));
    }

    private static void Cancel()
    {
        OutputHelpers.Heading("Cancellation");

        // Cancelled before it starts, so that every run prints the same thing.
        CancellationToken cancellationToken = new(canceled: true);
        try
        {
            _evaluator.EvaluateString("${{ customer.name }}", _context, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("The evaluation was cancelled.");
        }
    }
}
