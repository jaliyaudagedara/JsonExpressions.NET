# JavaScript functions

[`WithFunction`](../context.md#functions) takes the text of one JavaScript function, with no argument, one or several. The examples use the [example data](../syntax.md#example-data).

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("order", order)
    .WithData("taxRate", 0.15)
    .WithFunction("today", "() => new Date().toISOString().slice(0, 10)")
    .WithFunction("roundMoney", "value => Math.round(value * 100) / 100")
    .WithFunction(
        "lineTotal",
        """
        (item, taxRate) => {
            const net = item.price * item.quantity;
            return roundMoney(net * (1 + taxRate));
        }
        """);
```

| Expression | Result |
|---|---|
| `${{ today() }}` | The current date in UTC, such as `"2026-12-24"` |
| `${{ roundMoney(order.items[0].price) }}` | `10.1` |
| `${{ lineTotal(order.items[0], taxRate) }}` | `23.23` |

## Calling a function

- **Always write the `()`,** also when it takes no argument. `${{ today }}` is an error.
- **Pass it the data it needs,** as in `lineTotal(order.items[0], taxRate)`. A function can also read `order` from the context directly, but avoid that: it fails wherever the context has no `order`, and the call doesn't show that it needs one.
- **Pass every argument.** A missing one is `undefined`, not an error, so `${{ lineTotal(order.items[0]) }}` gives `null`.
- **Put fixed values in `WithData`,** like `taxRate`.

## Writing a function

- **Write an arrow function or a `function`.** Expressions use the name you give `WithFunction`, not one in the text.
- **Don't end it with `;`.** That is a syntax error.
- **Avoid `async`.** The result is a `Promise`, which gives its value only when it is the whole result of the expression.
- **Functions can call each other,** in any order. They can use the context only when they are called, not while they are created.
- **Nothing is kept between expressions.** Each expression creates its own functions, so a value that a function stores is gone in the next one. For a document with very many expressions, add only the functions it needs.
- **An expression can declare the same name.** That replaces the function for this expression only. So `const lineTotal = lineTotal(order.items[0], taxRate)` is a `ReferenceError`: use another name.

## When a function fails

Text that is not a function fails every expression with a `JsonExpressionException`, whose inner `ArgumentException` names the function. An error inside a function that an expression calls is the same as an error in the expression.

**Check your functions when your app starts.** `WithFunction` doesn't check the text, so a typo is found only when the first expression runs. Run a small one yourself, and a broken function throws straight away:

```csharp
evaluator.EvaluateString("${{ null }}", expressionContext); // throws if a function's text is broken
```
