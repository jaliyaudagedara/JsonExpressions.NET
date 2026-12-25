using System.Globalization;
using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// Limits for each JavaScript expression, and Jint's own options.
/// </summary>
internal static class JavaScriptExpressionLanguageOptionsSample
{
    private static readonly ExpressionContext _context = ShopData.CreateContext();

    public static void Run()
    {
        LimitEachExpression();
        ChangeTheCulture();
    }

    private static void LimitEachExpression()
    {
        OutputHelpers.Heading("Limits: a result longer than MaxResultLength");
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
            MaxResultLength = 10,
        };
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
        try
        {
            evaluator.EvaluateString("${{ order.items.map(item => item.name).join(', ') }}", _context);
        }
        catch (JsonExpressionException exception)
        {
            Console.WriteLine(exception.InnerException?.Message);
        }
    }

    private static void ChangeTheCulture()
    {
        OutputHelpers.Heading("ConfigureEngine: format numbers the German way");
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions => engineOptions.Culture = CultureInfo.GetCultureInfo("de-DE"),
        };
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
        OutputHelpers.Print(evaluator.EvaluateString("${{ order.items[1].price.toLocaleString() }}", _context));
    }
}
