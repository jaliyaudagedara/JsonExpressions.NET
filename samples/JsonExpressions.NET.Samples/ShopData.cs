using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Samples;

internal static class ShopData
{
    private const string Json =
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
                "name": "Ana",
                "first name": "Ana",
                "email": "ana@example.com"
            },
            "store": {
                "currency": "NZD",
                "freeShippingOver": 50,
                "shippingFee": 6.00
            }
        }
        """;

    public static ExpressionContext CreateContext()
    {
        JsonNode? shop = JsonNode.Parse(Json);

        return new ExpressionContext()
            .WithData("order", shop?["order"])
            .WithData("customer", shop?["customer"])
            .WithData("store", shop?["store"]);
    }
}
