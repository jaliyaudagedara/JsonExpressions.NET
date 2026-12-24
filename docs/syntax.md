# Expression syntax

An expression goes inside `${{ }}`, in a JSON string value. This page has the full rules, which are the same for every language.

The examples use JavaScript. Its own rules are in [javascript.md](javascript.md).

An example in quotes, such as `"${{ order.items.length }}"`, is a string value as written in JSON text. For `EvaluateString`, pass what is between the quotes: `evaluator.EvaluateString("${{ order.items.length }}", expressionContext)` gives `2`.

## Example data

The examples in these docs read this shop order. `order`, `customer` and `store` are each stored in the context under that name:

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
        "name": "Ana",
        "first name": "Ana",
        "email": "ana@example.com"
    },
    "store": {
        "currency": "NZD",
        "freeShippingOver": 50,
        "shippingFee": 6.00
    }
}
```

## Where expressions are found

Only **string values** are scanned. Property names, numbers, booleans and nulls are copied unchanged, at every level of the document.

The scan sees the string after JSON unescaping, so in JSON text:

- quotes inside an expression are escaped as usual: `"${{ customer[\"first name\"] }}"` runs `customer["first name"]`;
- `"\u0024{{ x }}"` is a marker too, because `\u0024` is `$`.

An expression can span several lines. JSON text cannot hold a raw line break inside a string, so write it as `\n`. A string set from C# code can hold real line breaks: the [sample](../samples/JsonExpressions.NET.Samples/Program.cs) shows one.

## Markers

A string value is one of three kinds. Only a marker on its own keeps the type of its result:

| String value | Kind | Result |
|---|---|---|
| `"${{ expr }}"` and nothing else | Whole value | The result, with its type kept |
| `"text ${{ expr }} text"`, or several markers | Interpolation | Always a string, with each marker replaced by its result as [text](#interpolation-text) |
| Anything else | Literal | Unchanged |

- **Spaces inside a marker don't matter.** `${{ x }}` and `${{x}}` are the same.
- **Spaces outside it do.** `" ${{ x }}"` is an interpolation, so it gives a string.
- **There is no escape sequence.** `"$${{ order.items[0].price }}"` gives `"$10.10"`. To write a literal `${{`, use an expression that returns it: `"${{ '${{' }}"`.
- **Put parentheses around a JavaScript object.** `"${{ ({a: 1}) }}"` gives `{"a":1}`. Without them, JavaScript reads `{` as the start of a block, and `"${{ {a: 1} }}"` gives `1`.
- **An expression can hold several statements.** End with the value you want: `"${{ var a = 1; a }}"` gives `1`. A declaration such as `var a = 1` has no value of its own, so `"${{ var a = 1; }}"` gives `null`, and `"${{ 5; var a = 1; }}"` gives `5`. Neither is an error.

### Choosing the type

A whole value has the type the expression returns. The JSON quotes around the marker don't make it a string. To get another type, convert in the expression:

| To get | Write | Result |
|---|---|---|
| The type the value has | `"${{ order.items[0].price }}"` | `10.10` |
| A string | `"${{ String(order.items.length) }}"` | `"2"` |
| A string with two decimals | `"${{ order.items[0].price.toFixed(2) }}"` | `"10.10"` |
| A number from text | `"${{ Number('42') }}"` | `42` |
| A boolean | `"${{ order.items.length > 1 }}"` | `true` |
| A fixed number or boolean | `42` or `true`, without quotes | Unchanged |

The last row is for JSON text and `JsonNode` values. `EvaluateString` always takes a string, so `EvaluateString("42", expressionContext)` gives the string `"42"`.

Two JavaScript rules to know:

- `String(order.items[0].price)` gives `"10.1"`, because JavaScript drops the last zero. Use `toFixed(2)` to keep it.
- `Boolean('false')` gives `true`, because the text isn't empty. Compare it instead: `value === 'true'`, where `value` is your text.

### Examples

How a string is split, and the text the language receives. The strings are shown without JSON quotes or escapes:

| String value | Kind | Parts |
|---|---|---|
| `${{ x }}` | Whole value | `x` |
| `${{ var a = 1; a }}` | Whole value | `var a = 1; a` |
| ``${{ `v ${n} w` }}`` | Whole value | `` `v ${n} w` `` |
| `${{ ({a: {b: 1}}).a.b }}` | Whole value | `({a: {b: 1}}).a.b` |
| `${{ "a\"}}" }}` | Whole value | `"a\"}}"` |
| `Hi ${{ x }}!` | Interpolation | `Hi `, then `x`, then `!` |
| `${{ a }} and ${{ b }}` | Interpolation | `a`, then ` and `, then `b` |
| `Total: $${{ p }}` | Interpolation | `Total: $`, then `p` |
| `x ${{ ({a:'}}'}).a }} y` | Interpolation | `x `, then `({a:'}}'}).a`, then ` y` |
| `${HOME}`, `{{name}}`, `$5`, `support@example.com` | Literal | Unchanged |
| `123`, `true`, `x > 1`, the empty string | Literal | Unchanged |

### Syntax errors

These values throw a [`JsonExpressionException`](errors.md) before the language runs:

| String value | Error |
|---|---|
| `a ${{ x`, `a ${{ x }` | The marker is not closed |
| `a ${{ '}}` | The marker is not closed: the `}}` is inside a quoted string |
| `${{}}`, `${{   }}` | The marker has no expression |

To check whether a string holds `${{` without evaluating it, call `JsonExpressionSyntax.ContainsExpression(value)`. It also returns `true` for these malformed values.

## Interpolation text

In an interpolation, each result becomes text:

| Result | Text |
|---|---|
| `null` or `undefined` | Nothing (the empty string) |
| A string | The string itself |
| A number or a boolean | Its JSON text: `"Price: ${{ order.items[0].price }}"` gives `"Price: 10.10"` |
| An object or an array | Compact JSON: `"Customer: ${{ ({name: 'José <b>'}) }}"` gives the text `Customer: {"name":"José <b>"}` |

Inside that compact JSON, an emoji or any other character outside the Basic Multilingual Plane becomes two `\uXXXX` escapes. A plain string keeps it as it is.

## Context names

A context name starts with an ASCII letter or `_`, followed by ASCII letters, digits or `_`. Names are case-sensitive. `WithData`, `WithFunction` and the `ExpressionContext` constructor throw an `ArgumentException` for any other name.

A language can refuse a name it cannot use: see [JavaScript's reserved names](javascript.md#reserved-names).

To load several names at once, pass a dictionary to the constructor:

```csharp
Dictionary<string, JsonNode?> data = new()
{
    ["order"] = order,
    ["customer"] = customer,
};
ExpressionContext expressionContext = new(data);
```

The constructor also takes a `JsonObject`, and makes each of its properties a name. It does not add one entry for the object itself. `JsonNode.Parse` returns a `JsonNode`, so call `AsObject()` on it first. With `order` from the [example data](#example-data):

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

`"${{ roundMoney(order.items[0].price * 0.15) }}"` now gives `1.52`. See [javascript.md](javascript.md#functions) for functions with no argument or several, and the JavaScript rules.

- **A name is either data or a function.** `WithData` and `WithFunction` throw an `ArgumentException` for a name the other one already added. Adding a function with the same name again replaces it.
- **The text is trusted code.** Never build it from user input: see [security.md](security.md#template-injection).

The language must support functions, or the evaluator throws an `ArgumentException`. The text works in one language only, so if you use several, keep the data in one context and add each language's functions to it. `WithFunction` returns a new context, so the shared one doesn't change:

```csharp
ExpressionContext shared = new ExpressionContext()
    .WithData("order", order);
ExpressionContext forJavaScript = shared
    .WithFunction("itemCount", "items => items.length");
```

## Single pass

Each string value is scanned once, and results are never scanned again. So `"${{ '${{ order.id }}' }}"` gives the text `"${{ order.id }}"`.

## Finding the end of a marker

A marker ends at the first `}}` that is not inside `{ }` or a quoted string. Quotes are `'`, `"` and `` ` ``, and a backslash inside them escapes the next character.

So `${{ ({a: {b: 1}}) }}` ends where you expect.

### Known limits of the scanner

The scanner only knows quotes and braces. It does not understand JavaScript, so these forms go wrong:

| Form | Example | What happens |
|---|---|---|
| A quote in a regular expression | `${{ /'/.test(order.giftMessage) }}` | Syntax error |
| A brace in a regular expression | `${{ /}/.test(order.giftMessage) }}` | Syntax error |
| `}}` in a regular expression | `${{ /a}}/.test(order.giftMessage) }}` | The marker ends too early: JavaScript `SyntaxError` |
| A quote or a brace in a comment | `${{ 1 // it's }}`, `${{ 1 /* { */ }}` | Syntax error |
| A template literal inside another | ``${{ `${ `}` }` }}`` | Syntax error |
| An extra `}` | `${{ 1 } }}` | Syntax error |

To avoid them:

- **In a regular expression,** write the character as an escape: `\x27` for `'`, `\x22` for `"`, `\x60` for a backtick, `\x7b` for `{` and `\x7d` for `}`.
- **In a comment,** leave out quotes and braces.
- **Instead of nesting template literals,** use a `var` or join strings with `+`.

In JSON text, a backslash must be doubled:

| Where | How to write it |
|---|---|
| JSON text, for `EvaluateJson` | `"${{ /\\x27/.test(order.giftMessage) }}"` |
| A C# verbatim string, for `EvaluateString` or a string you put in a `JsonNode` | `@"${{ /\x27/.test(order.giftMessage) }}"` |

With a single backslash, `\x` is not valid JSON, and `EvaluateJson` throws `JsonException`.
