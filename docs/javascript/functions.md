# JavaScript functions

A function is JavaScript text that expressions call by a name. Add it with `AddFunctions`:

```csharp
string calculateLineTotal =
    """
    (item, taxRate) => {
        const net = item.price * item.quantity;
        return roundMoney(net * (1 + taxRate));
    }
    """;
JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder()
    .AddFunctions("getToday", "() => new Date().toISOString().slice(0, 10)")
    .AddFunctions("roundMoney", "value => Math.round(value * 100) / 100")
    .AddFunctions("calculateLineTotal", calculateLineTotal)
    .Build();
JsonExpressionEvaluator evaluator = new(language);
ExpressionContext expressionContext = new ExpressionContext()
    .WithNode("order", order)
    .WithNode("taxRate", 0.15);
```

With the [example data](../example-data.md):

| Expression | Result |
|---|---|
| `${{ roundMoney(order.items[0].price * 0.15) }}` | `1.52` |
| `${{ calculateLineTotal(order.items[0], taxRate) }}` | `23.23` |

`${{ getToday() }}` gives the current date. `roundMoney` can be a cent off, because JavaScript has no `decimal`: see [Numbers](README.md#numbers).

- Write an arrow function or a `function`, without a `;` at the end.
- Pass the values a function needs as parameters, as `taxRate` here.
- To add several at once, pass a `Dictionary<string, string>` with their names and texts.
- A function can call the other functions, and use the libraries.
- It runs with the [limits](options.md) of the expression that calls it.
