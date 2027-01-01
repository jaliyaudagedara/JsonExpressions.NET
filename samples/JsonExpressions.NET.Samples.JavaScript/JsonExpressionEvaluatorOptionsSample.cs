using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// A limit for one evaluation, the same for every language.
/// </summary>
internal static class JsonExpressionEvaluatorOptionsSample
{
    public static void Run()
    {
        OutputHelpers.Heading("MaxOutputLength: the results of one evaluation are too long together");
        JsonExpressionEvaluatorOptions options = new()
        {
            MaxOutputLength = 20,
        };
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(), options);
        ExpressionContext expressionContext = ShopData.CreateContext();
        try
        {
            evaluator.EvaluateJson("""
                {
                    "to": "${{ customer.email }}",
                    "replyTo": "${{ customer.email }}"
                }
                """, expressionContext);
        }
        catch (JsonExpressionException exception)
        {
            OutputHelpers.Print(exception);
        }
    }
}
