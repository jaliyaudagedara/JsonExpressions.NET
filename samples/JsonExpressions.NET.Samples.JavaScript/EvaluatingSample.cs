using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// The three evaluate methods and cancellation.
/// </summary>
internal static class EvaluatingSample
{
    // Create it once and reuse it, also on several threads.
    private static readonly JsonExpressionEvaluator _evaluator = new(new JavaScriptExpressionLanguage());

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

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
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "to": "${{ customer.email }}",
                "subject": "Hi ${{ customer.name }}, we have your order",
                "orderId": "${{ order.id }}",
                "subtotal": "${{
                    order.items.reduce((sum, item) => sum + item.price * item.quantity, 0)
                }}",
                "replyTo": "support@example.com"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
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
        JsonNode? result = _evaluator.EvaluateNode(webhook, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void EvaluateOneString()
    {
        OutputHelpers.Heading("EvaluateString: one string");
        JsonNode? result = _evaluator.EvaluateString("Items: ${{ order.items.length }}", _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void Cancel()
    {
        OutputHelpers.Heading("Cancellation");

        // Already cancelled, so that every run prints the same.
        CancellationToken cancellationToken = new(canceled: true);
        try
        {
            _evaluator.EvaluateString("${{ customer.name }}", _expressionContext, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("The evaluation was cancelled.");
        }
    }
}
