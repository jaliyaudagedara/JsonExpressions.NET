# Example data

The examples in these docs use this shop order. `order`, `customer` and `store` are [variables](context.md):

```json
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
```

## The code around the examples

`shopJson` is the JSON above.

In JavaScript:

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.JavaScript;

JsonNode? shop = JsonNode.Parse(shopJson);
JsonNode? order = shop?["order"];
JsonNode? customer = shop?["customer"];
JsonNode? store = shop?["store"];

ExpressionContext expressionContext = new ExpressionContext()
    .WithNode("order", order)
    .WithNode("customer", customer)
    .WithNode("store", store);
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
```

In C#, create the evaluator with the C# language:

```csharp
using JsonExpressions.NET;
using JsonExpressions.NET.CSharp;

JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage());
```

The [sample apps](../samples/README.md) use the same data.
