using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.Samples.CSharp.Models;
using JsonExpressions.NET.Samples.CSharp.Services;
using JsonExpressions.NET.Samples.Shared;

namespace JsonExpressions.NET.Samples.CSharp;

/// <summary>
/// A builder: options, functions, a library, a reference and usings in one language, a function that is added while the
/// app runs, and several functions at once.
/// </summary>
internal static class CSharpExpressionLanguageBuilderSample
{
    private static readonly ExpressionContext _expressionContext = ShopData.CreateContext();

    public static void Run()
    {
        CSharpExpressionLanguage language = BuildALanguage();
        AddAFunctionLater(language);
        AddSeveralFunctionsAtOnce(language);
    }

    private static CSharpExpressionLanguage BuildALanguage()
    {
        OutputHelpers.Heading("Build: options, functions, a library, a reference and usings in one language");

        // The options say how expressions run.
        CSharpExpressionLanguageOptions options = new()
        {
            MaxResultLength = 10_000,
        };

        // The builder adds what expressions can use.
        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(options)
            .AddReferences(typeof(LineItem).Assembly)
            .AddUsings("JsonExpressions.NET.Samples.CSharp.Models")
            .AddUsings("System.Security.Cryptography")
            .AddFunctions("RoundMoney", (decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero))

            // Uses System.Security.Cryptography
            .AddFunctions(
                "HashEmail",
                "(string email) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email)))")
            .AddLibraries("Parcels", typeof(ParcelsHelper))
            .Build();
        JsonExpressionEvaluator evaluator = new(language);
        JsonNode? result = evaluator.EvaluateJson("""
            {
                "thirdOfPrice": "${{ RoundMoney(order.items[0].price / 3) }}",
                "parcelCount": "${{
                    Parcels.Count(order.items.Sum(item => item.quantity))
                }}",
                "emailHash": "${{ HashEmail(customer.email) }}",
                "largestLine": "${{
                    // Uses JsonExpressions.NET.Samples.CSharp.Models
                    order.items
                        .To<List<LineItem>>()
                        .Max(item => item.Price * item.Quantity)
                }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);

        return language;
    }

    private static void AddAFunctionLater(CSharpExpressionLanguage language)
    {
        OutputHelpers.Heading("A function that is added while the app runs");

        // A language never changes. A new builder from it gives a second language.
        CSharpExpressionLanguage discountLanguage = new CSharpExpressionLanguageBuilder(language)
            .AddFunctions("CalculateDiscount", "(decimal total) => total >= 20 ? RoundMoney(total * 0.1m) : 0")
            .Build();
        JsonExpressionEvaluator discountEvaluator = new(discountLanguage);
        JsonNode? result = discountEvaluator.EvaluateJson("""
            {
                "discount": "${{ CalculateDiscount(order.items[0].price * order.items[0].quantity) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }

    private static void AddSeveralFunctionsAtOnce(CSharpExpressionLanguage language)
    {
        OutputHelpers.Heading("Several functions at once");
        Dictionary<string, string> functions = new()
        {
            ["CalculateSubtotal"] =
                "(JsonExpressionValue items) => RoundMoney(items.Sum(item => item.price * item.quantity))",
            ["CountItems"] = "(JsonExpressionValue items) => items.Sum(item => item.quantity)",
        };
        CSharpExpressionLanguage orderLanguage = new CSharpExpressionLanguageBuilder(language)
            .AddFunctions(functions)
            .Build();
        JsonExpressionEvaluator orderEvaluator = new(orderLanguage);
        JsonNode? result = orderEvaluator.EvaluateJson("""
            {
                "subtotal": "${{ CalculateSubtotal(order.items) }}",
                "itemCount": "${{ CountItems(order.items) }}"
            }
            """, _expressionContext);
        OutputHelpers.Print(result);
    }
}
