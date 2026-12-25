using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples;

/// <summary>
/// Limits for the whole call, the same for every language.
/// </summary>
internal static class JsonExpressionEvaluatorOptionsSample
{
    private static readonly ExpressionContext _context = ShopData.CreateContext();

    public static void Run()
    {
        LimitTheWholeCall();
    }

    private static void LimitTheWholeCall()
    {
        OutputHelpers.Heading("Options: expressions that produce more than MaxOutputLength");
        JsonExpressionEvaluatorOptions options = new()
        {
            DocumentTimeout = TimeSpan.FromSeconds(5),
            MaxOutputLength = 10,
        };
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(), options);
        try
        {
            evaluator.EvaluateString("${{ order.items.map(item => item.name).join(', ') }}", _context);
        }
        catch (JsonExpressionException exception)
        {
            Console.WriteLine(exception.InnerException?.Message);
        }
    }
}
