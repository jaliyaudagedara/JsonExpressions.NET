using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// The functions of the facts that every language runs, written in C#.
/// </summary>
internal static class CSharpTexts
{
    public static LanguageTexts Facts { get; } = new()
    {
        Answer = "() => 42",
        Twice = "(JsonExpressionValue value) => value * 2",
        Add = "(JsonExpressionValue left, JsonExpressionValue right) => left + right",
        FourTimes = "(JsonExpressionValue value) => twice(twice(value))",
        NameOf = "(JsonExpressionValue item) => item.name",
        CountOf = "(JsonExpressionValue items) => items.Count()",
        TwiceFromShop = "(JsonExpressionValue value) => shop.twice(value)",
        ListOf = "(object value) => new[] { value }",
        ObjectOf = "object (object value) => new { value }",
        TotalQuantityOnSeveralLines =
            """
            // The sum of what isn't a gift.
            order.items
                .Select(item => new
                {
                    Quantity = (int)item.quantity, /* a comment
                    on two lines } */
                })
                .Sum(line => line.Quantity)
            """,
        NamesOnTwoLines =
            """
            order.items[0].name + @"
            and }} " + order.items[1].name
            """,
    };
}
