using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jint;
using JsonExpressions.NET;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples;

// Every section reads the docs' example data. The sections share one evaluator, which is immutable and thread-safe,
// unless they need options of their own.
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
// which needs parentheses. Each expression runs on its own, so another marker cannot call these functions: the next
// section shares one.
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

// WithFunction: functions that every expression can call. The text is code you write yourself, never text from a user.
PrintHeading("Functions shared by all expressions with WithFunction");
ExpressionContext contextWithFunctions = expressionContext
    .WithData("taxRate", 0.15)
    // No argument: still called with (), as today()
    .WithFunction("today", "() => new Date().toISOString().slice(0, 10)")
    // One argument
    .WithFunction("roundMoney", "value => Math.round(value * 100) / 100")
    // Several arguments: pass in all the data the function needs. It can call the other functions.
    .WithFunction(
        "lineTotal",
        """
        (item, taxRate) => {
            const net = item.price * item.quantity;
            return roundMoney(net * (1 + taxRate));
        }
        """);

// WithFunction doesn't check the text. In your app, run a small expression like this once at startup: it throws if a
// function's text is broken.
evaluator.EvaluateString("${{ null }}", contextWithFunctions);

Print(evaluator.EvaluateJson(
    """
    {
        "date": "${{ today() }}",
        "firstPrice": "${{ roundMoney(order.items[0].price) }}",
        "firstLine": "${{ lineTotal(order.items[0], taxRate) }}"
    }
    """,
    contextWithFunctions));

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

// ConfigureEngine: change Jint's own options, here the culture that toLocaleString formats with. The default is the
// invariant culture.
PrintHeading("Jint engine options with ConfigureEngine");
JavaScriptExpressionLanguageOptions germanOptions = new()
{
    ConfigureEngine = engineOptions => engineOptions.Culture = CultureInfo.GetCultureInfo("de-DE"),
};
JsonExpressionEvaluator german = new(new JavaScriptExpressionLanguage(germanOptions));
const string localPrice = "${{ order.items[1].price.toLocaleString() }}";
Console.WriteLine("Default culture, then de-DE:");
Print(evaluator.EvaluateString(localPrice, expressionContext));
Print(german.EvaluateString(localPrice, expressionContext));

// A C# function: SetValue gives it to each engine. It can run on several threads at once, and every expression can call
// it, so register only what every author may use.
PrintHeading("C# function with ConfigureEngine");
Func<string, string> formatSku = sku => sku.Replace("-", "", StringComparison.Ordinal);
JavaScriptExpressionLanguageOptions formattingOptions = new()
{
    ConfigureEngine = engineOptions => engineOptions.Configure(engine => engine.SetValue("formatSku", formatSku)),
};
JsonExpressionEvaluator formatting = new(new JavaScriptExpressionLanguage(formattingOptions));
Print(formatting.EvaluateJson(
    """
    {
        "sku": "${{ formatSku(order.items[0].sku) }}"
    }
    """,
    expressionContext));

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
