using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.CSharp;

/// <summary>
/// The mistakes that validating finds without running an expression.
/// </summary>
internal static class ValidatingSample
{
    private static readonly JsonExpressionEvaluator _evaluator = new(new CSharpExpressionLanguage());

    public static void Run()
    {
        OutputHelpers.Heading("ValidateJson: the names of the variables, without their values");
        IReadOnlyList<JsonExpressionError> errors = _evaluator.ValidateJson("""
            {
                "to": "${{ customer.email }}",
                "subject": "Hi ${{ customer.name + }}, we have your order",
                "orderId": "${{ (order.id }}"
            }
            """, ["customer", "order"]);
        foreach (JsonExpressionError error in errors)
        {
            Console.WriteLine($"{error.Path}: {error.Exception?.Message ?? error.Message}");
        }

        OutputHelpers.Heading("ValidateString: C# also finds a name that does not exist");
        foreach (JsonExpressionError error in _evaluator.ValidateString("${{ custmer.name }}", ["customer"]))
        {
            Console.WriteLine($"{error.Path}: {error.Exception?.Message ?? error.Message}");
        }
    }
}
