using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// How to register the evaluator in the services of an app, as in ASP.NET Core.
/// </summary>
internal static class ServicesSample
{
    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        RegisterTheLanguage();
        SetOptionsAndAddFunctions();
    }

    private static void RegisterTheLanguage()
    {
        OutputHelpers.Heading("AddJavaScriptExpressions, and an evaluator from the services");
        ServiceCollection services = new();
        services.AddJavaScriptExpressions();

        using ServiceProvider serviceProvider = services.BuildServiceProvider();
        JsonExpressionEvaluator evaluator = serviceProvider.GetRequiredService<JsonExpressionEvaluator>();

        JsonNode? result = evaluator.EvaluateString("Hi ${{ customer.name }}", _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void SetOptionsAndAddFunctions()
    {
        OutputHelpers.Heading("Options and a function, for the evaluator of one language");
        ServiceCollection services = new();
        services.AddJavaScriptExpressions(
            options => options.MaxResultLength = 1_000,
            (_, builder) => builder
                .AddFunctions("calculateLineTotal", "(price, quantity) => price * quantity"));

        using ServiceProvider serviceProvider = services.BuildServiceProvider();
        JsonExpressionEvaluator<JavaScriptExpressionLanguage> evaluator =
            serviceProvider.GetRequiredService<JsonExpressionEvaluator<JavaScriptExpressionLanguage>>();

        JsonNode? result = evaluator.EvaluateString(
            "${{ calculateLineTotal(order.items[0].price, order.items[0].quantity) }}",
            _expressionContext);
        OutputHelpers.Print(result);
    }
}
