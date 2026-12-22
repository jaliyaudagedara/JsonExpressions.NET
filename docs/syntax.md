# Expression syntax

An expression goes inside `${{ }}`, in a JSON string value. This page has the full rules, which are the same for every language.

The examples use JavaScript. Its own rules are in [javascript.md](javascript.md).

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

What surrounds the marker decides the type of the result:

| String value | Kind | Result |
|---|---|---|
| `"${{ expr }}"` and nothing else | Whole value | The result, with its type kept |
| `"text ${{ expr }} text"`, or several markers | Interpolation | Always a string, with each marker replaced by its result as [text](#interpolation-text) |
| Anything else | Literal | Unchanged |

- **Spaces inside a marker don't matter.** `${{ x }}` and `${{x}}` are the same.
- **Spaces outside it do.** `" ${{ x }}"` is an interpolation, so it gives a string.
- **To get a string from a whole value,** convert it: `"${{ String(order.items.length) }}"` gives `"2"`.
- **There is no escape sequence.** `"$${{ order.items[0].price }}"` gives `"$10.10"`. To write a literal `${{`, use an expression that returns it: `"${{ '${{' }}"`.
- **Put parentheses around a JavaScript object.** `"${{ ({a: 1}) }}"` gives `{"a":1}`. Without them, JavaScript reads `{` as the start of a block, and `"${{ {a: 1} }}"` gives `1`.
- **An expression can hold several statements.** The result is the value of the last one: `"${{ var a = 1; a }}"` gives `1`.

### Examples

How a string is split, and the text the language receives:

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
| An object or an array | Compact JSON: `${{ ({name: 'José <b>'}) }}` gives `{"name":"José <b>"}` |

Inside that compact JSON, an emoji or any other character outside the Basic Multilingual Plane becomes two `\uXXXX` escapes. A plain string keeps it as it is.

## Context names

A name given to `ExpressionContext.WithData` starts with an ASCII letter or `_`, followed by ASCII letters, digits or `_`. Names are case-sensitive.

A language can refuse a name it cannot use: see [JavaScript's reserved names](javascript.md#reserved-names).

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
| A C# verbatim string, for `Evaluate` | `@"${{ /\x27/.test(order.giftMessage) }}"` |

With a single backslash, `\x` is not valid JSON, and `EvaluateJson` throws `JsonException`.
