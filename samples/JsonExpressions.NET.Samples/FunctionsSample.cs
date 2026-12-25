using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples;

/// <summary>
/// Functions that every expression can call, added with <see cref="ExpressionContext.WithFunction"/>.
/// </summary>
internal static class FunctionsSample
{
    public static void Run()
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

        // The text of a function is code you write yourself, never text from a user.
        ExpressionContext context = ShopData.CreateContext()
            .WithData("taxRate", 0.15)
            .WithFunction("today", "() => new Date().toISOString().slice(0, 10)")
            .WithFunction("roundMoney", "value => Math.round(value * 100) / 100")
            .WithFunction(
                "lineTotal",
                """
                (item, taxRate) => {
                    const net = item.price * item.quantity;
                    return roundMoney(net * (1 + taxRate));
                }
                """);

        // Run a small expression once when your app starts: it throws if a function's text is broken.
        evaluator.EvaluateString("${{ null }}", context);

        OutputHelpers.Heading("WithFunction: functions with no argument, one and several");
        OutputHelpers.Print(evaluator.EvaluateJson(
            """
            {
                "date": "${{ today() }}",
                "firstPrice": "${{ roundMoney(order.items[0].price) }}",
                "firstLine": "${{ lineTotal(order.items[0], taxRate) }}"
            }
            """,
            context));
    }
}
