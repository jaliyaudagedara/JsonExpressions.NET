using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Samples.Shared;

/// <summary>
/// The shop order that the samples read.
/// </summary>
public static class ShopData
{
    private const string ShopJson =
        """
        {
            "order": {
                "id": 12345678901234567890,
                "placedAt": "2026-12-22T09:30:00Z",
                "items": [
                    {
                        "sku": "PEN-01",
                        "name": "pen",
                        "price": 10.10,
                        "quantity": 2
                    },
                    {
                        "sku": "NB-02",
                        "name": "notebook",
                        "price": 4.50,
                        "quantity": 1
                    }
                ],
                "giftMessage": "it's a gift",
                "note": null
            },
            "customer": {
                "name": "John Doe",
                "first name": "John",
                "email": "john.doe@example.com"
            },
            "store": {
                "currency": "NZD",
                "freeShippingOver": 50,
                "shippingFee": 6.00
            }
        }
        """;

    private static readonly JsonNode? _shop = JsonNode.Parse(ShopJson);

    /// <summary>
    /// The order.
    /// </summary>
    public static JsonNode? Order => _shop?["order"];

    /// <summary>
    /// The customer who placed the order.
    /// </summary>
    public static JsonNode? Customer => _shop?["customer"];

    /// <summary>
    /// The store that sells the items.
    /// </summary>
    public static JsonNode? Store => _shop?["store"];

    /// <summary>
    /// Creates a context with the variables <c>order</c>, <c>customer</c> and <c>store</c>.
    /// </summary>
    public static ExpressionContext CreateContext()
    {
        return new ExpressionContext()
            .WithNode("order", Order)
            .WithNode("customer", Customer)
            .WithNode("store", Store);
    }
}
