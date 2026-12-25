# Expression syntax

An expression goes inside `${{ }}`, in a JSON string value. This page has the full rules for markers. They are the same for every language. What an expression can use comes from the [context](context.md).

The examples use JavaScript. Its own rules are in [JavaScript expressions](javascript/README.md).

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

An expression can span several lines. JSON text cannot hold a raw line break inside a string, so write it as `\n`. A string set from C# code can hold real line breaks: the [sample](../samples/JsonExpressions.NET.Samples/SyntaxSample.cs) shows one.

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

### The type of a result

A whole value has the type the expression returns. The JSON quotes around the marker don't make it a string. To get another type, convert it in the expression: see [JavaScript types](javascript/README.md#choosing-the-type).

A number or boolean written without quotes in the document is copied as it is. `EvaluateString` always takes a string, so `EvaluateString("42", expressionContext)` gives the string `"42"`.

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
| `null` | Nothing (the empty string) |
| A string | The string itself |
| A number or a boolean | Its JSON text: `"Price: ${{ order.items[0].price }}"` gives `"Price: 10.10"` |
| An object or an array | Compact JSON: `"Customer: ${{ ({name: 'José <b>'}) }}"` gives the text `Customer: {"name":"José <b>"}` |

Inside that compact JSON, an emoji or any other character outside the Basic Multilingual Plane becomes two `\uXXXX` escapes. A plain string keeps it as it is.

## Results are not evaluated again

Only the JSON you pass in is searched for markers, never the results. If `order.giftMessage` holds the text `${{ customer.email }}`, then `"${{ order.giftMessage }}"` gives that text as it is, and `customer.email` is not read.

## Finding the end of a marker

A marker ends at the first `}}` that is not inside `{ }` or a quoted string. Quotes are `'`, `"` and `` ` ``, and a backslash inside them escapes the next character.

So `${{ ({a: {b: 1}}) }}` ends where you expect.

The scanner only knows quotes and braces, not the language. A quote or a brace that the language would ignore, such as one in a comment, can end the marker in the wrong place or give a syntax error. See [what to avoid in JavaScript](javascript/README.md#quotes-and-braces).
