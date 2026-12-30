using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// What a failed expression throws, and what a broken function throws.
/// </summary>
internal static class ErrorsSample
{
    private static readonly JsonExpressionEvaluator _evaluator = new(new JavaScriptExpressionLanguage());

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        ReadAMissingProperty();
        AddABrokenFunction();
    }

    private static void ReadAMissingProperty()
    {
        OutputHelpers.Heading("JsonExpressionException: the customer has no phone");
        try
        {
            _evaluator.EvaluateJson("""
                {
                    "phone": "${{ customer.phone.number }}"
                }
                """, _expressionContext);
        }
        catch (JsonExpressionException exception)
        {
            OutputHelpers.Print(exception);
        }
    }

    // A broken function throws when the language is built.
    private static void AddABrokenFunction()
    {
        OutputHelpers.Heading("InvalidOperationException: a function with a mistake in its text");
        JavaScriptExpressionLanguageBuilder builder = new JavaScriptExpressionLanguageBuilder()
            .AddFunctions("roundMoney", "value => Math.round(value *) / 100");
        try
        {
            builder.Build();
        }
        catch (InvalidOperationException exception)
        {
            Console.WriteLine($"Message: {exception.Message}");
            Console.WriteLine($"Inner exception: {exception.InnerException?.GetType().Name}");
            Console.WriteLine($"Cause: {exception.InnerException?.Message}");
        }
    }
}
