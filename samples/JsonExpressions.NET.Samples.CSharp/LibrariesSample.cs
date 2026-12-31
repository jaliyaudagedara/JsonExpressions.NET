using System.Text.Json.Nodes;
using Humanizer;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.CSharp.Services;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.CSharp;

/// <summary>
/// Libraries that every expression can use: a class of this app, and a NuGet package.
/// </summary>
internal static class LibrariesSample
{
    // Create the language once and reuse it.
    private static readonly CSharpExpressionLanguage _language = new CSharpExpressionLanguageBuilder()
        .AddReferences(typeof(StringHumanizeExtensions).Assembly)
        .AddUsings("Humanizer")
        .AddLibraries("Parcels", typeof(ParcelsHelper))
        .Build();

    private static readonly JsonExpressionEvaluator _evaluator = new(_language);

    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        UseAClassOfThisApp();
        UseANuGetPackage();
    }

    private static void UseAClassOfThisApp()
    {
        OutputHelpers.Heading("Libraries: a class of this app");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "parcelCount": "${{ Parcels.Count(order.items.Sum(item => item.quantity)) }}",
                "label": "${{ Parcels.CreateLabel(order.id, customer.name) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void UseANuGetPackage()
    {
        OutputHelpers.Heading("Libraries: a NuGet package");
        JsonNode? result = _evaluator.EvaluateJson("""
            {
                "summary": "${{ "item".ToQuantity(order.items.Count()) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }
}
