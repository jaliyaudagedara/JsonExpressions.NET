using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples;

/// <summary>
/// What a failed expression throws.
/// </summary>
internal static class ErrorsSample
{
    public static void Run()
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

        OutputHelpers.Heading("JsonExpressionException: the customer has no phone");
        try
        {
            evaluator.EvaluateJson(
                """
                {
                    "phone": "${{ customer.phone.number }}"
                }
                """,
                ShopData.CreateContext());
        }
        catch (JsonExpressionException exception)
        {
            Console.WriteLine($"Path: {exception.Path}");
            Console.WriteLine($"Expression: {exception.Expression}");
            Console.WriteLine($"Inner exception: {exception.InnerException?.GetType().Name}");
        }
    }
}
