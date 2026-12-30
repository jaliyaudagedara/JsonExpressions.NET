# Syntax

Write an expression between `${{` and `}}`, in a JSON string value. The `${{ }}` is called a marker. The examples read the [example data](example-data.md).

| String value | Result |
|---|---|
| `"${{ order.items[0].quantity }}"` | `2`. A marker on its own keeps the type of its result |
| `"Quantity: ${{ order.items[0].quantity }}"` | `"Quantity: 2"`. With text around it, the result is a string |
| `"$${{ order.items[0].price }}"` | `"$10.10"` |

Other text stays as it is, also `${HOME}` and `{{name}}`.

With text around a marker, `null` becomes empty text, and an object or an array becomes its JSON text.

Only string values are evaluated. Property names are not, and neither is a `${{ }}` inside a variable or a result.

## An expression over several lines

Code goes in as it is, with its quotes, line breaks and comments. With several statements, `return` the value. In JavaScript:

```text
{
    "shipping": "${{
        // free over the limit
        const subtotal = order.items.reduce(
            (sum, item) => sum + item.price * item.quantity,
            0);

        return subtotal >= store.freeShippingOver ? "free" : "standard";
    }}"
}
```

This gives `{"shipping":"standard"}`.

In C#:

```text
{
    "shipping": "${{
        // free over the limit
        decimal subtotal = order.items.Sum(item => item.price * item.quantity);

        return subtotal >= store.freeShippingOver ? "free" : "standard";
    }}"
}
```

This gives `{"shipping":"standard"}`.

Text with a plain `"` or a line break in a marker isn't valid JSON. `EvaluateJson` reads it, but other tools may not. To save it as JSON, use a `JsonObject` of System.Text.Json or a serializer.

If one marker has a plain `"` or a line break, the code of every marker in that text is taken as it is written. So don't write `\"` for a quote in another one.

## The end of a marker

A marker ends at the first `}}` that isn't in quotes, in a comment, in a regular expression or inside `{ }`. After a `//` comment, put the `}}` on the next line.

To write `${{` as text, use an expression: `"${{ "${{" }}"` gives `"${{"`.

## Finding an expression

To check whether a string has a `${{`, call `JsonExpressionEvaluator.ContainsExpression(value)`.
