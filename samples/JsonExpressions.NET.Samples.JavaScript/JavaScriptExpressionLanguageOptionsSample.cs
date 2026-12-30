using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// The limit for each JavaScript expression, and Jint's own options with ConfigureEngine.
/// </summary>
internal static class JavaScriptExpressionLanguageOptionsSample
{
    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        LimitEachExpression();
        ChangeTheTimeZone();
    }

    private static void LimitEachExpression()
    {
        OutputHelpers.Heading("MaxResultLength: one result is too long");
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxResultLength = 10,
        };
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
        try
        {
            evaluator.EvaluateString("${{ order.items.map(item => item.name) }}", _expressionContext);
        }
        catch (JsonExpressionException exception)
        {
            OutputHelpers.Print(exception);
        }
    }

    private static void ChangeTheTimeZone()
    {
        OutputHelpers.Heading("ConfigureEngine: set the time zone");
        JavaScriptExpressionLanguageOptions options = new()
        {
            ConfigureEngine = engineOptions =>
                engineOptions.TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland"),
        };
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
        JsonNode? result = evaluator.EvaluateString(
            "${{ new Date(order.placedAt).toLocaleString() }}",
            _expressionContext);
        OutputHelpers.Print(result);
    }
}
