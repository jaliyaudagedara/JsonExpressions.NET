using JsonExpressions.NET.JavaScript;

namespace JsonExpressions.NET.Samples;

/// <summary>
/// A library that every expression can use, added with <see cref="ExpressionContext.WithLibrary"/>.
/// </summary>
internal static class LibrariesSample
{
    // Create a library once and pass it to every context. A downloaded file, such as moment.min.js, works the same way.
    private static readonly ExpressionLibrary _parcels = ExpressionLibrary.FromFile(
        Path.Combine(AppContext.BaseDirectory, "Libraries", "parcels.js"));

    public static void Run()
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
        ExpressionContext context = ShopData.CreateContext()
            .WithLibrary("parcels", _parcels);

        // Read each library once when your app starts: it throws if the library is broken.
        evaluator.EvaluateString("${{ typeof parcels }}", context);

        OutputHelpers.Heading("WithLibrary: a JavaScript library file");
        OutputHelpers.Print(evaluator.EvaluateJson(
            """
            {
                "parcelCount": "${{ parcels.count(order.items) }}",
                "label": "${{ parcels.label(order.id, customer.name) }}"
            }
            """,
            context));
    }
}
