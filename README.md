# JsonExpressions.NET

JsonExpressions.NET evaluates expressions inside JSON. Write `${{ expr }}` in a string value, pass in your data, and get back a new `JsonNode` with the results filled in. Use it for configuration, templates and messages that need a little logic.

With the `JsonExpressions.NET.JavaScript` package, you write expressions in JavaScript, and [Jint](https://github.com/sebastienros/jint) runs them. You can also [add your own language](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/languages.md).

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

**For a whole document as text, use `EvaluateJson`.** `EvaluateString` and `EvaluateNode` never parse JSON: give either one a document as a C# string, and you get one string back, not an object, and no error.

Every method returns a `JsonNode?`. Read a single value with `GetValue<T>()`, such as `count?.GetValue<int>()`, or call `ToString()` for its text. When an expression gives `null`, you get a C# `null`.

Each call returns a new result and leaves your document and data unchanged.

Create one evaluator and reuse it: it is safe to use from several threads. It reads your document and data without copying them, so do not change them while an evaluation is running.

`WithData` returns a new context and leaves the original unchanged, so use the one it returns. If your data is already in a `Dictionary<string, JsonNode?>`, pass it to the constructor instead: `new ExpressionContext(data)`. See [context names](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/syntax.md#context-names).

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

The full rules are in [docs/syntax.md](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/syntax.md).

## Safety

Expressions have no host or .NET access, and run with limits on time, memory and output. Two rules to follow:

- **Put text your users type in the context, never in the document or in a string you pass to `EvaluateString`.** A marker in either one runs as an expression.
- **Run expressions from people you don't trust in a separate process or container.** An expression can still end the process it runs in.

Read [docs/security.md](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/security.md) before you accept expressions from other people.

## Documentation

These links follow the `main` branch, which can be ahead of the version you use.

- [Syntax](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/syntax.md): markers, interpolation and context names.
- [JavaScript](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/javascript.md): numbers, result conversion, limits and engine settings.
- [Errors](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/errors.md): the exceptions and what they carry.
- [Security](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/security.md): untrusted authors and text, logging and limits.
- [Writing a language](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/languages.md): implementing `IExpressionLanguage`.
- [Samples](https://github.com/JaliyaUdagedara/JsonExpressions.NET/tree/main/samples): a console app.

## Versioning

Any 0.x release may change `IExpressionLanguage`. A new [Jint major version](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/docs/javascript.md#jint-version) is also a breaking release.

## Licence

[MIT](https://github.com/JaliyaUdagedara/JsonExpressions.NET/blob/main/LICENSE)
