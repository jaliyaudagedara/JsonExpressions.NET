# JsonExpressions.NET

A .NET library that lets you write logic in JSON, in JavaScript or C#.

Your app has some data. Here it is a variable with the name `order`:

```json
{
  "customer": "John Doe",
  "total": 2500
}
```

Your JSON has expressions in `${{ }}` that use it:

```json
{
  "greeting": "Hi ${{ order.customer }}",
  "nextOrderDiscount": "${{ order.total > 2000 ? 10 : 5 }}%",
  "freeShipping": "${{ order.total > 100 }}"
}
```

The result:

```json
{
  "greeting": "Hi John Doe",
  "nextOrderDiscount": "10%",
  "freeShipping": true
}
```

There are three parts:

- **The JSON** has expressions in it.
- **The context** is your data: the variables that expressions read.
- **The language** is how expressions are written, JavaScript or C#, and what they can call.

The project is in early development (0.x), so its API may change between releases.

## Why JsonExpressions.NET?

JSON can hold data, but no logic. With JsonExpressions.NET, you write the logic in the JSON itself.

- **To change the logic, change the JSON.** Your app stays the same.
- **The logic is JavaScript or C#,** not a new language to learn.
- **Results keep their type.** `freeShipping` above is a boolean, not text. An expression can also give an object or an array.
- **Expressions can call your own functions and libraries.**

If only the values in your JSON change, and not the logic, you don't need it: set them in your app.

## Install

| Package | Expressions | Example |
|---|---|---|
| `JsonExpressions.NET.JavaScript` | JavaScript, run by [Jint][jint] | `${{ order.items.map(item => item.name) }}` |
| `JsonExpressions.NET.CSharp` | C#, compiled by [Roslyn][roslyn] | `${{ order.items.Select(item => item.name) }}` |

Install the package of the language you want. While 0.3.0 is in beta, the command needs `--prerelease`:

```shell
dotnet add package JsonExpressions.NET.JavaScript --prerelease
dotnet add package JsonExpressions.NET.CSharp --prerelease
```

Both need .NET 10 or later, and are tested on .NET 10 and .NET 11. See [Choosing a language][choosing].

## Quick start

This turns a shop order into an order confirmation.

### The context

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.JavaScript; // or JsonExpressions.NET.CSharp

ExpressionContext expressionContext = new ExpressionContext()
    .WithJson("order", """
    {
        "placedAt": "2026-12-22T09:30:00Z",
        "items": [
            {
                "name": "pen",
                "price": 10.10,
                "quantity": 2
            },
            {
                "name": "notebook",
                "price": 4.50,
                "quantity": 1
            }
        ]
    }
    """)
    .WithNode("customer", new JsonObject
    {
        ["name"] = "John Doe",
        ["email"] = "john.doe@example.com"
    })
    .WithNode("isMember", true)
    .WithNode("discountPercentage", 10)
    .WithString("shopName", "Paper Shop");
```

`WithJson` takes JSON text, `WithNode` takes a `JsonNode`, number, boolean, `DateTime` or `DateTimeOffset`, and `WithString` takes plain text. For an object of your app, use `WithNode("order", JsonSerializer.SerializeToNode(order, JsonSerializerOptions.Web))`. More in [Context][context].

### JavaScript expressions

```csharp
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

JsonNode? result = evaluator.EvaluateJson("""
    {
        "greeting": "Hi ${{ customer.name }}, thank you for shopping at ${{ shopName }}",
        "freeShipping": "${{ isMember }}",
        "customer": "${{ customer }}",
        "lines": "${{
            order.items.map(item => ({
                name: item.name,
                total: item.price * item.quantity
            }))
        }}",
        "discount": "${{ discountPercentage }}%",
        "total": "${{
            const subtotal = order.items.reduce(
                (sum, item) => sum + item.price * item.quantity,
                0);

            return subtotal * (100 - discountPercentage) / 100;
        }}"
    }
    """, expressionContext);

Console.WriteLine(result);
```

This prints:

```json
{
  "greeting": "Hi John Doe, thank you for shopping at Paper Shop",
  "freeShipping": true,
  "customer": {
    "name": "John Doe",
    "email": "john.doe@example.com"
  },
  "lines": [
    {
      "name": "pen",
      "total": 20.2
    },
    {
      "name": "notebook",
      "total": 4.5
    }
  ],
  "discount": "10%",
  "total": 22.23
}
```

### C# expressions

```csharp
JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage());

JsonNode? result = evaluator.EvaluateJson("""
    {
        "greeting": "Hi ${{ customer.name }}, thank you for shopping at ${{ shopName }}",
        "freeShipping": "${{ isMember }}",
        "customer": "${{ customer }}",
        "lines": "${{
            order.items
                .Select(item => new
                {
                    item.name,
                    total = item.price * item.quantity
                })
        }}",
        "discount": "${{ discountPercentage }}%",
        "total": "${{
            decimal subtotal = order.items.Sum(item => item.price * item.quantity);

            return subtotal * (100 - discountPercentage) / 100;
        }}"
    }
    """, expressionContext);

Console.WriteLine(result);
```

The result is the same, but the totals of the lines are `20.20` and `4.50`, because C# expressions calculate with `decimal`.

`EvaluateJson` takes JSON text. Expressions in it can have plain quotes and line breaks, which other JSON parsers don't accept. For a `JsonNode` you already have, use `EvaluateNode`, and for a single string, `EvaluateString`. More in [Evaluating][evaluating].

### In your app

Create one evaluator and reuse it. In [ASP.NET Core][aspnet], one call registers it: `builder.Services.AddJavaScriptExpressions()` or `builder.Services.AddCSharpExpressions()`.

## Syntax

| String value | Result |
|---|---|
| `"${{ order.items[0].price }}"` | `10.10`. An expression on its own keeps the type of its result |
| `"Total: ${{ order.items[0].price }}"` | `"Total: 10.10"`. With text around it, the result is a string |

An expression can have quotes, line breaks, comments and several statements. More in [Syntax][syntax].

## Functions and libraries

Expressions can call functions and libraries that you add to the language.

In JavaScript, a library is a JavaScript file. This example uses [Moment][moment]. For how to add the file to your project, see [JavaScript libraries][javascript-libraries].

```csharp
JavaScriptLibrary moment = JavaScriptLibrary.FromFile(Path.Combine(AppContext.BaseDirectory, "moment.min.js"));
JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder()
    .AddFunctions("getInitials", "name => name.split(' ').map(part => part[0]).join('')")
    .AddLibraries("moment", moment)
    .Build();
JsonExpressionEvaluator evaluator = new(language);

JsonNode? result = evaluator.EvaluateJson("""
    {
        "initials": "${{ getInitials(customer.name) }}",
        "orderDate": "${{ moment.utc(order.placedAt).format('DD MMM YYYY') }}"
    }
    """, expressionContext);
```

The result:

```json
{
  "initials": "JD",
  "orderDate": "22 Dec 2026"
}
```

In C#, a library is a class. Here it is a class of your app:

```csharp
public static class PricingHelper
{
    public static decimal AddTax(decimal amount, decimal taxRate)
    {
        return Math.Round(amount * (1 + taxRate), 2, MidpointRounding.AwayFromZero);
    }
}
```

Expressions can also use NuGet packages. This example uses [Humanizer][humanizer]:

```shell
dotnet add package Humanizer.Core
```

```csharp
using Humanizer;

CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    // Humanizer, for ToQuantity in the summary
    .AddReferences(typeof(StringHumanizeExtensions).Assembly)
    .AddUsings("Humanizer")
    .AddFunctions("GetInitials", (string name) => string.Concat(name.Split(' ').Select(part => part[0])))
    .AddLibraries("Pricing", typeof(PricingHelper))
    .Build();
JsonExpressionEvaluator evaluator = new(language);

JsonNode? result = evaluator.EvaluateJson("""
    {
        "initials": "${{ GetInitials(customer.name) }}",
        "priceWithTax": "${{ Pricing.AddTax(order.items[0].price, 0.15m) }}",
        "summary": "${{ "item".ToQuantity(order.items.Count()) }}"
    }
    """, expressionContext);

Console.WriteLine(result);
```

This prints:

```json
{
  "initials": "JD",
  "priceWithTax": 11.62,
  "summary": "2 items"
}
```

More in [Functions and libraries][functions].

## Security

Expressions are code.

- Don't put text from a user into the JSON. Use a variable.
- If you don't trust the people who write the expressions, never use C#, and run JavaScript in a separate process or container.

More in [Security][security].

## Documentation

- [Documentation][docs]: all pages
- [Errors][errors]: finding out why an expression failed
- [Samples][samples]: an app for each language

## Licence

[MIT][licence]

[choosing]: docs/README.md#choosing-a-language
[context]: docs/context.md
[evaluating]: docs/evaluating.md
[errors]: docs/errors.md
[syntax]: docs/syntax.md
[functions]: docs/functions-and-libraries.md
[aspnet]: docs/aspnet-core.md
[security]: docs/security.md
[docs]: docs/README.md
[samples]: samples/README.md
[licence]: LICENSE
[jint]: https://github.com/sebastienros/jint
[roslyn]: https://github.com/dotnet/roslyn
[moment]: https://momentjs.com
[javascript-libraries]: docs/javascript/libraries.md
[humanizer]: https://github.com/Humanizr/Humanizer
