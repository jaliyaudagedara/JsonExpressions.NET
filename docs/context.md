# Context

An `ExpressionContext` holds the variables that expressions can read:

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithJson("customer", """
    {
        "name": "John Doe"
    }
    """)
    .WithNode("taxRate", 0.15)
    .WithString("shopName", "Paper Shop");
```

`${{ customer.name }}` gives `"John Doe"`, `${{ taxRate }}` gives `0.15`, and `${{ shopName }}` gives `"Paper Shop"`.

| Method | You pass |
|---|---|
| `WithJson` | JSON text |
| `WithNode` | A `JsonNode` you already have, or a number, boolean, `DateTime` or `DateTimeOffset` |
| `WithString` | Text. It stays text, even if it is `true` or JSON |

- Don't pass a string to `WithNode`. The compiler reports it: see [JSONEXPR001](errors.md#jsonexpr001-a-string-can-be-json-or-plain-text).
- Each method returns a new context. The one you call it on doesn't change.
- JSON has no dates, so `WithNode("placedAt", date)` makes it text, such as `2026-12-22T09:30:00Z`.
- JSON has no `NaN` or infinity, so a variable can't be one: you get an `ArgumentException`.
- An expression can read every variable, so pass only what its author may see.
- A name has only the letters A to Z and a to z, digits and `_`. It can't start with a digit. JavaScript also [reserves some names](javascript/README.md#names).

## An object of your app

Turn it into a `JsonNode` first:

```csharp
JsonNode? customerNode = JsonSerializer.SerializeToNode(customer, JsonSerializerOptions.Web);
ExpressionContext expressionContext = new ExpressionContext()
    .WithNode("customer", customerNode);
```

`JsonSerializerOptions.Web` writes the property `Name` as `name`, so an expression reads `customer.name`.
