using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

internal static class JavaScriptTexts
{
    /// <summary>
    /// The library of the shared facts.
    /// </summary>
    public const string ShopLibrary = "exports.twice = value => value * 2;";

    /// <summary>
    /// Gets the functions of the shared facts, written in JavaScript.
    /// </summary>
    public static LanguageTexts Facts { get; } = new()
    {
        Answer = "() => 42",
        Twice = "value => value * 2",
        Add = "(left, right) => left + right",
        FourTimes = "value => twice(twice(value))",
        NameOf = "item => item.name",
        CountOf = "items => items.length",
        TwiceFromShop = "value => shop.twice(value)",
        ListOf = "value => [value]",
        ObjectOf = "value => ({ value })",
        TotalQuantityOnSeveralLines =
            """
            // The sum of what isn't a gift.
            var total = 0;
            for (var item of order.items) {
                total += item.quantity; /* a comment
                on two lines } */
            }
            total
            """,
        NamesOnTwoLines =
            """
            `${order.items[0].name}
            and }} ${order.items[1].name}`
            """,
    };
}
