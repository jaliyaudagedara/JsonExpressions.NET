using System.Text.Json.Nodes;
using JsonExpressions.NET.JavaScript;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.JavaScript;

/// <summary>
/// A library, Moment, downloaded from a URL.
/// </summary>
internal static class LibraryFromUrlSample
{
    public static async Task RunAsync()
    {
        OutputHelpers.Heading("Libraries: Moment, downloaded from a URL");
        string momentText;
        try
        {
            using HttpClient httpClient = new();
            momentText = await httpClient.GetStringAsync(
                new Uri("https://cdn.jsdelivr.net/npm/moment@latest/min/moment.min.js"));
        }
        catch (HttpRequestException exception)
        {
            Console.WriteLine($"Moment could not be downloaded: {exception.Message}");

            return;
        }

        JavaScriptLibrary moment = JavaScriptLibrary.FromText(momentText);
        JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder()
            .AddLibraries("moment", moment)
            .Build();
        JsonExpressionEvaluator evaluator = new(language);
        ExpressionContext expressionContext = ShopData.CreateContext();
        JsonNode? result = evaluator.EvaluateJson("""
            {
                "placedOn": "${{ moment.utc(order.placedAt).format('DD MMM YYYY') }}"
            }
            """, expressionContext);
        OutputHelpers.Print(result);
    }
}
