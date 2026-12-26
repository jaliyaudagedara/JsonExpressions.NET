# JsonExpressions.NET

JsonExpressions.NET evaluates expressions inside JSON. Write `${{ expr }}` in a string value, pass in your data, and get back a new `JsonNode` with the results filled in. Use it for configuration, templates and messages that need a little logic.

The `${{ }}` syntax will look familiar if you have used GitHub Actions or Azure Pipelines. Inside it, you write JavaScript, which the `JsonExpressions.NET.JavaScript` package runs with [Jint](https://github.com/sebastienros/jint). You can also [add your own language](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/languages.md).

The project is in early development (0.x), so its API may change between releases.

## Install

```shell
dotnet add package JsonExpressions.NET.JavaScript
```

It needs .NET 10 or later, and brings in `JsonExpressions.NET.Core`, which finds the expressions in the document.

## Quick start

This turns a shop order into the body of an order confirmation:

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.JavaScript;

JsonNode? order = JsonNode.Parse(
    """
    {
        "placedAt": "2026-12-22T09:30:00Z",
        "items": [
            {
                "price": 10.10,
                "quantity": 2
            },
            {
                "price": 4.50,
                "quantity": 1
            }
        ]
    }
    """);
JsonNode? customer = JsonNode.Parse(
    """
    {
        "name": "Ana"
    }
    """);
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("order", order)
    .WithData("customer", customer);
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

JsonNode? result = evaluator.EvaluateJson(
    """
    {
        "greeting": "Hi ${{ customer.name }}",
        "firstPrice": "${{ order.items[0].price }}",
        "itemCount": "${{ order.items.length }}",
        "subtotal": "${{ order.items.reduce((sum, item) => sum + item.price * item.quantity, 0) }}",
        "replyTo": "support@example.com"
    }
    """,
    expressionContext);

Console.WriteLine(result);
```

This prints:

```json
{
  "greeting": "Hi Ana",
  "firstPrice": 10.10,
  "itemCount": 2,
  "subtotal": 24.7,
  "replyTo": "support@example.com"
}
```

## Context

The `ExpressionContext` holds everything your expressions can use:

| To add | Use |
|---|---|
| Data | `.WithData("order", order)` |
| Several names at once | `new ExpressionContext(dictionary)` |
| A function, called as `${{ roundMoney(4.567) }}` | `.WithFunction("roundMoney", "value => Math.round(value * 100) / 100")` |
| A [library](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/javascript/libraries.md) such as Moment, used as `${{ moment.utc(order.placedAt).format('DD MMM YYYY') }}` | `.WithLibrary("moment", ExpressionLibrary.FromFile("moment.min.js"))` |

Each `With` method returns a new context, so use the one it returns. More in [Context](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/context.md).

## Evaluate

There are three methods, named after what you pass in:

| Method | You pass |
|---|---|
| `EvaluateJson` | JSON text |
| `EvaluateNode` | A `JsonNode` you already have |
| `EvaluateString` | One string value, such as `Hi ${{ customer.name }}` |

```csharp
JsonNode? greeting = evaluator.EvaluateString("Hi ${{ customer.name }}", expressionContext); // "Hi Ana"
JsonNode? count = evaluator.EvaluateString("${{ order.items.length }}", expressionContext); // 2
```

- **For a whole document as text, use `EvaluateJson`.** The other two never parse JSON.
- **A failed expression throws a `JsonExpressionException`,** which says where it was and what went wrong. See [Errors](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/errors.md).
- **Create one evaluator and reuse it.** It is safe to use from several threads.

More in [Evaluating](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/evaluating.md).

## Syntax

With the data above:

| String value | Result | Rule |
|---|---|---|
| `"${{ order.items[0].price }}"` | `10.10` | A marker on its own keeps the type |
| `"Total: ${{ order.items[0].price }}"` | `"Total: 10.10"` | Text around a marker gives a string |
| `"${{ ({ total: order.items[0].price * 2 }) }}"` | `{"total":20.2}` | An object needs parentheses |
| `"$${{ order.items[0].price }}"` | `"$10.10"` | A `$` before a marker is ordinary text |
| `"${{ '${{' }}"` | `"${{"` | How to write a literal `${{` |
| `"${HOME}"`, `"123"` | Unchanged | Everything else is left alone |

The full rules are in [Syntax](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/syntax.md).

## Safety

Expressions have no host or .NET access unless you add it, and run with limits on time, memory and output. Two rules to follow:

- **Put text your users type in the context with `WithData`.** Never put it in the document, in the text of a function or library, or in a string you pass to `EvaluateString`: those run as code.
- **Run expressions from people you don't trust in a separate process or container.** An expression can still end the process it runs in.

Read [Security](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/security.md) before you accept expressions from other people.

## Documentation

These links follow the `main` branch, which can be ahead of the version you use.

- [All features](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/README.md): start here.
- [Context](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/context.md): data, functions, libraries and names.
- [Evaluating](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/evaluating.md): the three methods, options, cancellation and threads.
- [Syntax](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/syntax.md): markers and interpolation.
- [JavaScript](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/javascript/README.md): numbers, results, functions, libraries and options.
- [Errors](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/errors.md): the exceptions and what they carry.
- [Security](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/security.md): untrusted authors and text, logging and limits.
- [Writing a language](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/languages.md): implementing `IExpressionLanguage`.
- [Samples](https://github.com/JaliyaUdagedara/JsonExpressions.NET/tree/main/samples): a console app.

## Versioning

Any 0.x release may change `IExpressionLanguage`. A new [Jint major version](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/javascript/options.md#jint-version) is also a breaking release.

## Licence

[MIT](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/LICENSE)
