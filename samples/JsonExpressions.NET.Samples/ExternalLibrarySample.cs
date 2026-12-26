using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples;

/// <summary>
/// An external library, Moment, downloaded from a URL and added with <see cref="ExpressionContext.WithLibrary"/>.
/// </summary>
internal static class ExternalLibrarySample
{
    public static async Task RunAsync()
    {
        // Download once, when your app starts. This URL always gives the latest version: in your own app, use an exact
        // one, such as moment@2.31.0, so that an update can't change the code you run.
        using HttpClient httpClient = new();
        string momentText = await httpClient.GetStringAsync(
            new Uri("https://cdn.jsdelivr.net/npm/moment/min/moment.min.js"));

        // Create the library once and pass it to every context.
        ExpressionLibrary moment = ExpressionLibrary.FromText(momentText);

        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
        ExpressionContext context = ShopData.CreateContext()
            .WithLibrary("moment", moment);

        // Read the library once when your app starts: it throws if the library is broken.
        evaluator.EvaluateString("${{ typeof moment }}", context);

        OutputHelpers.Heading("WithLibrary: Moment, downloaded from a URL");
        OutputHelpers.Print(evaluator.EvaluateJson(
            """
            {
                "placedOn": "${{ moment.utc(order.placedAt).format('DD MMM YYYY') }}"
            }
            """,
            context));
    }
}
