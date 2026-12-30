using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.CSharp;

/// <summary>
/// What a failed expression throws, how to add a missing cast, and what a broken function throws.
/// </summary>
internal static class ErrorsSample
{
    private static readonly JsonExpressionEvaluator _evaluator = new(new CSharpExpressionLanguage());

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        ReadAMissingProperty();
        AddAMissingCast();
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

    // A variable is a JsonExpressionValue, so a method that takes an int needs a cast.
    private static void AddAMissingCast()
    {
        OutputHelpers.Heading("JsonExpressionException: a missing cast");
        try
        {
            _evaluator.EvaluateString("${{ new string('*', order.items[0].quantity) }}", _expressionContext);
        }
        catch (JsonExpressionException exception)
        {
            OutputHelpers.Print(exception);
        }

        OutputHelpers.Heading("The same expression with the cast (int)");
        JsonNode? result = _evaluator.EvaluateString(
            "${{ new string('*', (int)order.items[0].quantity) }}",
            _expressionContext);
        OutputHelpers.Print(result);
    }

    // A broken function throws when the language is built.
    private static void AddABrokenFunction()
    {
        OutputHelpers.Heading("InvalidOperationException: a function with a mistake in its text");
        CSharpExpressionLanguageBuilder builder = new CSharpExpressionLanguageBuilder()
            .AddFunctions("RoundMoney", "(decimal value) => Math.Round(value *, 2)");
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
