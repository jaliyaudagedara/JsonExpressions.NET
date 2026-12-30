# C# libraries

A library is a class that expressions can use by a name. It can be a class of your app, of .NET or of a NuGet package.

```csharp
public static class PricingHelper
{
    public static decimal WithTax(decimal amount, decimal taxRate)
    {
        return Math.Round(amount * (1 + taxRate), 2, MidpointRounding.AwayFromZero);
    }
}
```

```csharp
CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    .AddLibraries("Pricing", typeof(PricingHelper))
    .Build();
JsonExpressionEvaluator evaluator = new(language);
```

With the [example data](../example-data.md), `${{ Pricing.WithTax(order.items[0].price, 0.15m) }}` gives `11.62`.

- The class must be public, and not generic.
- If the class isn't static, expressions can also create objects of it, with `new` and the name.
- Expressions use the name you give in `AddLibraries`, here `Pricing`, and not the name of the class.
- A method can also take an object or an array from your data, as [a function](functions.md) can.

Many .NET classes, such as `Math`, `DateTimeOffset` and `Regex`, work [without adding them](references-and-usings.md#what-is-there-by-default). To use a whole namespace or a NuGet package, [add a reference and a using](references-and-usings.md).
