# JavaScript expressions

`JsonExpressions.NET.JavaScript` runs expressions with Jint, a JavaScript engine for .NET. There is no browser and no Node.js, so `console`, `fetch` and `require` don't exist.

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.JavaScript;

ExpressionContext expressionContext = new ExpressionContext()
    .WithJson("customer", """
    {
        "name": "John Doe"
    }
    """);
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

JsonNode? result = evaluator.EvaluateString("Hi ${{ customer.name.toUpperCase() }}", expressionContext);

Console.WriteLine(result);
```

This prints:

```text
Hi JOHN DOE
```

You can use all the JavaScript that [Jint supports](https://github.com/sebastienros/jint#features), such as `Map`, `Date`, regular expressions, destructuring, classes and `try`/`catch`. `import` doesn't work.

To run expressions of people you don't trust, see [Security](../security.md).

The examples below are common cases, not a full list. They use the [example data](../example-data.md).

## Reading data

Every value is a plain JavaScript value:

| Expression | Result |
|---|---|
| `${{ order.items[0].name }}` | `"pen"` |
| `${{ order.items.length }}` | `2` |
| `${{ order.items.filter(item => item.price > 5).map(item => item.name) }}` | `["pen"]` |
| `${{ customer.name.toUpperCase() }}` | `"JOHN DOE"` |
| `${{ customer['first name'] }}` | `"John"` |

An expression gets a copy of the variables. If it changes them, your data stays the same.

## Null and missing properties

| Expression | Result |
|---|---|
| `${{ customer.phone }}` | `null` |
| `${{ customer.phone ?? 'none' }}` | `"none"` |
| `${{ customer.phone?.number }}` | `null` |
| `${{ customer.phone.number }}` | Error: `Cannot read properties of undefined (reading 'number')` |
| `${{ custmer.name }}` | Error: `custmer is not defined` |

A misspelt property gives `null`, not an error.

## Numbers

| Expression | Result |
|---|---|
| `${{ order.items[0].price }}` | `10.10`. A number you only read stays as it is |
| `${{ order.items[0].price * 2 }}` | `20.2`. JavaScript drops the last zero |
| `${{ 'Price: ' + order.items[0].price }}` | `"Price: 10.1"`, for the same reason |
| `${{ (order.items[0].price * 2).toFixed(2) }}` | `"20.20"`, as text |
| `${{ order.discount * 2 }}` | `null`, because there is no `discount` |

A rounded price can be a cent off, because JavaScript has no `decimal`: `${{ Math.round(24.70 * 1.15 * 100) / 100 }}` gives `28.4`, not `28.41`. For exact prices, use [C#](../csharp/README.md).

An integer in your data that is larger than 9007199254740991 is a `BigInt`. Calculate with `1n`, not `1`: `${{ order.id + 1n }}` gives `12345678901234567891`.

Numbers are formatted with the invariant culture, not the culture of the machine. `toLocaleString` and `Intl` format most languages like English: `${{ (1234.5).toLocaleString('de-DE') }}` gives `"1,234.5"`.

## Several statements

With several statements, `return` the value. For an example, see [An expression over several lines](../syntax.md#an-expression-over-several-lines). You can also leave out `return`. The result is then the value of the last statement.

If the result is a promise, you get its value. `await` works only inside an `async` function.

The result is written as `JSON.stringify` writes it, so a `Map` or a `Set` gives `{}`. Use `Object.fromEntries(map)` or `[...set]` instead.

To give an object, write parentheses around it, because JavaScript reads a `{` at the start as a block: `${{ ({ name: customer.name }) }}` gives `{"name":"John Doe"}`. The same goes for an arrow function: `item => ({ name: item.name })`.

## Backslashes

With `EvaluateJson`, `/\d+/`, `/a\/b/` and `'\n'` work as you write them. In a marker on one line without a plain `"`, JSON turns `\\` into `\`, so `'a\\b'` becomes `'a\b'`. To keep both, write the code with double quotes or over several lines: `"${{ "a\\b" }}"` gives `"a\\b"`.

Some programs write `</` as `<\/` in JSON. An expression gives the same result either way.

## Dates

A `Date` becomes text: `${{ new Date(order.placedAt) }}` gives `"2026-12-22T09:30:00.000Z"`.

Dates use UTC, whatever the time zone of the machine is. To use another one, see [Jint's own options](options.md#jints-own-options).

## Your own code

| To | Use |
|---|---|
| Call a function that you write in JavaScript | [`AddFunctions("calculateLineTotal", calculateLineTotal)`](functions.md) |
| Use a JavaScript library, such as Moment | [`AddLibraries("moment", moment)`](libraries.md) |

## Names

A variable, a function or a library can't have a name that JavaScript reserves, such as `class`, `new` or `undefined`.

## Speed

Each expression copies the variables it reads, which takes time if a variable is large. To read many values from a large variable, write one expression that returns an object.

## Errors

The [exception](../errors.md) has the cause as its inner exception:

| Inner exception | Cause |
|---|---|
| `JavaScriptException` of Jint | The expression threw an error, or is not valid JavaScript |
| `PromiseRejectedException` of Jint | The expression gave a `Promise` that was rejected |
| `InvalidOperationException` | Its result can't be JSON, such as a function without `()` |
| `ArgumentException` | A variable has a [reserved name](#names), or the name of a function or a library |

If Jint knows the line and column of the error, they are in the `Location` of the `JavaScriptException`. The line is counted from 1, in the expression, function or library that failed. In an expression, the column is counted from 0.

For the exceptions of the limits, see [Options](options.md).
