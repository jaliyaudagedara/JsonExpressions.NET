# C# functions

A function is C# code that expressions call by a name. It can be a method of your app, such as this one, or a lambda:

```csharp
public static class OrderHelper
{
    public static decimal CalculateLineTotal(JsonExpressionValue item, decimal taxRate)
    {
        decimal net = item["price"] * item["quantity"];

        return Math.Round(net * (1 + taxRate), 2, MidpointRounding.AwayFromZero);
    }
}
```

A [`JsonExpressionValue`](json-expression-value.md) is a value from your data, here one item of an order. In your app, you [read its properties with `["..."]`](json-expression-value.md#in-the-code-of-your-app).

Add functions with `AddFunctions`:

```csharp
CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    .AddFunctions("GetToday", () => DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
    .AddFunctions("RoundMoney", (decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero))
    .AddFunctions("CalculateLineTotal", OrderHelper.CalculateLineTotal)
    .Build();
JsonExpressionEvaluator evaluator = new(language);
ExpressionContext expressionContext = new ExpressionContext()
    .WithNode("order", order)
    .WithNode("taxRate", 0.15);
```

With the [example data](../example-data.md):

| Expression | Result |
|---|---|
| `${{ RoundMoney(order.items[0].price * 0.15m) }}` | `1.52` |
| `${{ CalculateLineTotal(order.items[0], taxRate) }}` | `23.23` |

`${{ GetToday() }}` gives the current date.

- A function can't read the variables. Pass it what it needs, as `taxRate` here.
- Make a function thread-safe: several threads can call it at the same time.
- The types of its parameters and its result must be public. To return a `new { ... }`, write `object` before the parameters: `object (string name) => new { name }`.

## Parameters

Use `decimal`, `string` or `bool` for a single value. For another type, such as `int`, the expression [needs a cast](README.md#when-you-need-a-cast). For a `decimal?`, write `(decimal?)order.discount` if the value can be null or missing. Use `JsonExpressionValue` for an object or an array.

To get a class of your app from a `JsonExpressionValue`, call [`To<T>()`](json-expression-value.md#tot):

```csharp
CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    .AddFunctions(
        "CalculateTotal",
        (JsonExpressionValue items) => items.To<LineItem[]>().Sum(item => item.Price * item.Quantity))
    .Build();
```

`${{ CalculateTotal(order.items) }}` gives `24.70`. [`LineItem`](references-and-usings.md) is a class of your app.

## A function as text

If your app reads functions from a file or a database, pass the text of a lambda:

```csharp
string calculateLineTotal =
    """
    (JsonExpressionValue item, decimal taxRate) =>
    {
        decimal net = item.price * item.quantity;
        return RoundMoney(net * (1 + taxRate));
    }
    """;
CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    .AddFunctions("RoundMoney", (decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero))
    .AddFunctions("CalculateLineTotal", calculateLineTotal)
    .Build();
```

In text, you read a property with a dot, as in an expression. The text can call the other functions. To add several texts at once, pass a `Dictionary<string, string>` with their names and texts.

To use a class without its namespace, [add a using](references-and-usings.md):

```csharp
CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    .AddUsings("System.Security.Cryptography")
    .AddFunctions(
        "HashEmail",
        "(string email) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email)))")
    .Build();
```
