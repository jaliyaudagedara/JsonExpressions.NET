using System.Text.Json;
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples;

// Every section reads the docs' example data and, apart from the options section, shares one evaluator, which is
// immutable and thread-safe.
JsonSerializerOptions indented = new()
{
    WriteIndented = true,
    IndentSize = 4,
};
ExpressionContext expressionContext = ShopData.CreateContext();
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

// EvaluateJson: the template is JSON text, such as a file or a stored template.
PrintHeading("Order confirmation with EvaluateJson");
Print(evaluator.EvaluateJson(
    """
    {
        "to": "${{ customer.email }}",
        "replyTo": "support@example.com",
        "subject": "Hi ${{ customer.name }}, we have your order",
        "orderId": "${{ order.id }}",
        "placedAt": "${{ new Date(order.placedAt).toISOString() }}",
        "firstPrice": "${{ order.items[0].price }}",
        "currency": "${{ store.currency }}",
        "subtotal": "${{ order.items.reduce((sum, item) => { return sum + item.price * item.quantity; }, 0) }}",
        "phone": "${{ customer.phone }}"
    }
    """,
    expressionContext));

// EvaluateNode: the template is already a tree, such as one built in code.
PrintHeading("Webhook payload with EvaluateNode");
JsonObject webhook = new()
{
    ["event"] = "order.placed",
    ["orderId"] = "${{ order.id }}",
    ["skus"] = "${{ order.items.map(item => item.sku) }}",
};
Print(evaluator.EvaluateNode(webhook, expressionContext));

// A multi-line expression: JSON text cannot hold a raw line break inside a string, so a longer expression is set
// from C#.
PrintHeading("Multi-line expression in a JsonNode");
JsonObject shipping = new()
{
    ["shipping"] = """
        ${{
            var subtotal = order.items.reduce((sum, item) => sum + item.price * item.quantity, 0);
            subtotal >= store.freeShippingOver ? 0 : store.shippingFee
        }}
        """,
};
Print(evaluator.EvaluateNode(shipping, expressionContext));

// Functions: an expression can define functions and variables. Its last statement gives the result, here an object,
// which needs parentheses. Each expression runs on its own, so another marker cannot call these functions.
PrintHeading("Functions in an expression");
JsonObject invoice = new()
{
    ["invoice"] = """
        ${{
            function roundMoney(value) {
                return Math.round(value * 100) / 100;
            }

            function discountRate(quantity) {
                if (quantity >= 10) {
                    return 0.2;
                }

                return quantity >= 2 ? 0.1 : 0;
            }

            function toLine({ sku, price, quantity }) {
                const discount = roundMoney(price * quantity * discountRate(quantity));

                return { sku, quantity, discount, total: roundMoney(price * quantity - discount) };
            }

            const lines = order.items.map(toLine);
            const subtotal = roundMoney(lines.reduce((sum, line) => sum + line.total, 0));
            const shipping = subtotal >= store.freeShippingOver ? 0 : store.shippingFee;

            ({
                lines,
                subtotal,
                shipping,
                total: roundMoney(subtotal + shipping),
                summary: `${lines.length} items for ${customer.name}`
            })
        }}
        """,
};
Print(evaluator.EvaluateNode(invoice, expressionContext));

// Whole values and embedded markers: a marker that is the whole string keeps the result's type, and a marker among
// other text gives a string. A number read unchanged keeps its text, and a computed one gets JavaScript's.
PrintHeading("Embedded markers and whole values");
Print(evaluator.EvaluateJson(
    """
    {
        "wholeValue": "${{ order.items.length }}",
        "embedded": "Items: ${{ order.items.length }}",
        "unchangedPrice": "${{ order.items[0].price }}",
        "computedPrice": "${{ order.items[0].price * 2 }}",
        "literals": [
            "${HOME}",
            "123"
        ]
    }
    """,
    expressionContext));
Console.WriteLine("One string, without a document, with EvaluateString:");
Print(evaluator.EvaluateString("Items: ${{ order.items.length }}", expressionContext));

// Options: tighten the limits each expression runs under, for example for authors you trust less.
PrintHeading("Options: a shorter ExpressionTimeout and a lower MaxResultLength");
JavaScriptExpressionLanguageOptions options = new()
{
    ExpressionTimeout = TimeSpan.FromMilliseconds(500),
    MaxResultLength = 10,
};
JsonExpressionEvaluator limited = new(new JavaScriptExpressionLanguage(options));
Print(limited.EvaluateJson(
    """
    {
        "fits": "${{ customer.name.toUpperCase() }}"
    }
    """,
    expressionContext));
Console.WriteLine("The result is longer than MaxResultLength:");
PrintFailure(
    limited,
    """
    {
        "tooLong": "${{ order.items.map(item => item.name).join(', ') }}"
    }
    """);

// Errors: every evaluation failure is a JsonExpressionException that names the path of the failing value.
PrintHeading("Catching JsonExpressionException");
PrintFailure(
    evaluator,
    """
    {
        "phone": "${{ customer.phone.number }}"
    }
    """);

// Cancellation: pass a token to stop an evaluation, for example when a request is aborted. This one is cancelled
// up front, so that every run prints the same thing.
PrintHeading("Cancellation");
using CancellationTokenSource cancellation = new();
await cancellation.CancelAsync();
try
{
    evaluator.EvaluateNode(webhook, expressionContext, cancellation.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("The evaluation was cancelled.");
}

// Helpers
void PrintHeading(string heading)
{
    Console.WriteLine();
    Console.WriteLine($"== {heading} ==");
}

void Print(JsonNode? result)
{
    Console.WriteLine(result?.ToJsonString(indented));
}

void PrintFailure(JsonExpressionEvaluator failingEvaluator, string json)
{
    try
    {
        failingEvaluator.EvaluateJson(json, expressionContext);
    }
    catch (JsonExpressionException exception)
    {
        Console.WriteLine($"Path: {exception.Path}");
        Console.WriteLine($"Expression: {exception.Expression}");
        Console.WriteLine($"Inner exception: {exception.InnerException?.GetType().Name}");
    }
}
