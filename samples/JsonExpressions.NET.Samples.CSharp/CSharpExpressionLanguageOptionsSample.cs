using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.CSharp;

/// <summary>
/// The limit for each C# expression.
/// </summary>
internal static class CSharpExpressionLanguageOptionsSample
{
    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        LimitEachExpression();
    }

    private static void LimitEachExpression()
    {
        OutputHelpers.Heading("MaxResultLength: one result is too long");
        CSharpExpressionLanguageOptions options = new()
        {
            MaxResultLength = 10,
        };
        JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage(options));
        try
        {
            evaluator.EvaluateString("${{ order.items.Select(item => item.name) }}", _expressionContext);
        }
        catch (JsonExpressionException exception)
        {
            OutputHelpers.Print(exception);
        }
    }
}
