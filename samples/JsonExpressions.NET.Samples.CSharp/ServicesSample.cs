using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET.Samples.CSharp;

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
        OutputHelpers.Heading("AddCSharpExpressions, and an evaluator from the services");
        ServiceCollection services = new();
        services.AddCSharpExpressions();

        using ServiceProvider provider = services.BuildServiceProvider();
        JsonExpressionEvaluator evaluator = provider.GetRequiredService<JsonExpressionEvaluator>();

        JsonNode? result = evaluator.EvaluateString("Hi ${{ customer.name }}", _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void SetOptionsAndAddFunctions()
    {
        OutputHelpers.Heading("Options and a function, for the evaluator of one language");
        ServiceCollection services = new();
        services.AddCSharpExpressions(
            options => options.MaxResultLength = 1_000,
            (_, builder) => builder
                .AddFunctions("CalculateLineTotal", (decimal price, decimal quantity) => price * quantity));

        using ServiceProvider provider = services.BuildServiceProvider();
        JsonExpressionEvaluator<CSharpExpressionLanguage> evaluator =
            provider.GetRequiredService<JsonExpressionEvaluator<CSharpExpressionLanguage>>();

        JsonNode? result = evaluator.EvaluateString(
            "${{ CalculateLineTotal(order.items[0].price, order.items[0].quantity) }}",
            _expressionContext);
        OutputHelpers.Print(result);
    }
}
