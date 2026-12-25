# Context

The `ExpressionContext` holds everything your expressions can use. It works the same way for every language:

| To add | Use |
|---|---|
| [Data](#data) | `WithData` |
| [A function](#functions) | `WithFunction` |
| [A library](#libraries), such as Moment | `WithLibrary` |

A context never changes. Each `With` method returns a new one, so use the one it returns.

The examples use JavaScript and the [example data](syntax.md#example-data).

## Data

`WithData` adds a `JsonNode` under a name:

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("order", order)
    .WithData("taxRate", 0.15);
```

`"${{ order.items.length }}"` now gives `2`.

The data is not copied, so don't change it while an evaluation is running.

### Loading several names at once

Pass a dictionary to the constructor:

```csharp
Dictionary<string, JsonNode?> data = new()
{
    ["order"] = order,
    ["customer"] = customer,
};
ExpressionContext expressionContext = new(data);
```

The constructor also takes a `JsonObject`, and makes each of its properties a name. It does not add one entry for the object itself. `JsonNode.Parse` returns a `JsonNode`, so call `AsObject()` on it first. With `order` from the [example data](syntax.md#example-data):

| Context | Expressions read |
|---|---|
| `new ExpressionContext().WithData("order", order)` | `order.id`, `order.items` |
| `new ExpressionContext(order.AsObject())` | `id`, `items`. There is no `order` |

To add a dictionary to a context you already have, such as one with functions, use a loop:

```csharp
foreach ((string name, JsonNode? value) in data)
{
    expressionContext = expressionContext.WithData(name, value);
}
```

## Functions

`WithFunction` adds a function that every expression can call. Its text is written in the evaluator's language, here JavaScript:

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("order", order)
    .WithFunction("roundMoney", "value => Math.round(value * 100) / 100");
```

`"${{ roundMoney(order.items[0].price * 0.15) }}"` now gives `1.52`. See [JavaScript functions](javascript/functions.md) for functions with no argument or several, and the JavaScript rules.

- **The text is trusted code.** Never build it from user input: see [Security](security.md#template-injection).

The language must support functions, or the evaluator throws an `ArgumentException`.

## Libraries

`WithLibrary` adds a whole library that every expression can use. Create the library once, for example in a static field, and pass it to each context:

```csharp
private static readonly ExpressionLibrary _moment = ExpressionLibrary.FromFile("moment.min.js");
```

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("order", order)
    .WithLibrary("moment", _moment);
```

`"${{ moment.utc(order.placedAt).format('DD MMM YYYY') }}"` now gives `"22 Dec 2026"`. See [JavaScript libraries](javascript/libraries.md) for the files that work, and the JavaScript rules.

- **`FromFile` reads the file once,** when you call it. Use a full path in your app, such as `Path.Combine(AppContext.BaseDirectory, "moment.min.js")`, and copy the file to the output folder: the [sample](../samples/JsonExpressions.NET.Samples/LibrariesSample.cs) does this. If you already have the text, use `ExpressionLibrary.FromText`.
- **You choose the name,** whatever the file calls itself.
- **A library is trusted code.** Get the file from a source you trust, and keep it with your app. Expressions never download anything.

The language must support libraries, or the evaluator throws an `ArgumentException`.

## Names

A context name starts with an ASCII letter or `_`, followed by ASCII letters, digits or `_`. Names are case-sensitive. The `With` methods and the `ExpressionContext` constructor throw an `ArgumentException` for any other name.

A language can refuse a name it cannot use: see [JavaScript's reserved names](javascript/README.md#reserved-names).

**Each name is used once.** Data, functions and libraries share the same names, so adding a function with the name of some data throws an `ArgumentException`. Adding the same kind again with the same name replaces it.
