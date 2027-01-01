using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// The variables that expressions read: a method for each kind of value, and a context that several evaluations share.
/// </summary>
internal static class ContextSample
{
    private static readonly JsonExpressionEvaluator _evaluator = new(new JavaScriptExpressionLanguage());

    // The variables that are the same for every evaluation.
    private static readonly ExpressionContext _baseExpressionContext = new ExpressionContext()
        .WithNode("store", ShopData.Store);

    public static void Run()
    {
        AddVariables();
        ReuseAContext();
    }

    private static void AddVariables()
    {
        OutputHelpers.Heading("A method for each kind of value");
        ExpressionContext expressionContext = new ExpressionContext()
            .WithJson("customer", """
            {
                "name": "John Doe"
            }
            """)
            .WithNode("order", ShopData.Order)
            .WithNode("taxRate", 0.15)
            .WithNode("isMember", true)
            .WithString("greeting", "Hi");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "message": "${{ greeting }} ${{ customer.name }}",
                "firstItem": "${{ order.items[0].name }}",
                "taxRate": "${{ taxRate }}",
                "isMember": "${{ isMember }}"
            }
            """, expressionContext);
        OutputHelpers.Print(result);
    }

    private static void ReuseAContext()
    {
        OutputHelpers.Heading("One context for several evaluations");

        // WithNode returns a new context, so the base context never has the order.
        ExpressionContext expressionContext = _baseExpressionContext
            .WithNode("order", ShopData.Order);
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "currency": "${{ store.currency }}",
                "firstItem": "${{ order.items[0].name }}"
            }
            """, expressionContext);
        OutputHelpers.Print(result);
        Console.WriteLine($"Variables of the base context: {string.Join(", ", _baseExpressionContext.Variables.Keys)}");
    }
}
