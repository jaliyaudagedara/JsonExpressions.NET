# Errors

When an expression fails, the evaluator throws a `JsonExpressionException`:

| Property | What it holds |
|---|---|
| `Path` | Where the failing value is in the document, such as `$.items[2].price` |
| `Expression` | The text of the expression. For a [syntax error](syntax.md#syntax-errors), the whole string value |
| `Language` | The language that ran the expression, or `null` for a syntax error |
| `InnerException` | The cause, when there is one |

Core sets these inner exceptions:

- `TimeoutException`: the call took longer than `DocumentTimeout`.
- `InvalidOperationException`: the results together are longer than `MaxOutputLength`.

For the JavaScript ones, see [JavaScript errors](javascript/README.md#errors).

A result also fails if it cannot be written as JSON, or makes the document more than 64 levels deep.

## Example

This uses the [example data](syntax.md#example-data) and the JavaScript language. The customer has no `phone`, so reading `phone.number` fails:

```csharp
try
{
    evaluator.EvaluateJson(
        """
        {
            "phone": "${{ customer.phone.number }}"
        }
        """,
        expressionContext);
}
catch (JsonExpressionException exception)
{
    Console.WriteLine($"Path: {exception.Path}");
    Console.WriteLine($"Expression: {exception.Expression}");
    Console.WriteLine($"Inner exception: {exception.InnerException?.GetType().Name}");
}
```

This prints:

```text
Path: $.phone
Expression: customer.phone.number
Inner exception: JavaScriptErrorException
```

Before you log an exception, read [what is safe to log](security.md#logging-and-sensitive-data).

## Other exceptions

Problems outside an expression are ordinary .NET exceptions:

| Problem | `EvaluateJson` | `EvaluateNode` |
|---|---|---|
| Text that is not valid JSON, such as `Hi ${{ customer.name }}` | `JsonException`. For one string, use `EvaluateString` | Does not apply |
| Duplicate property names | `JsonException` | `ArgumentException` |
| A document nested more than 64 levels deep | `JsonException` | `JsonException` |
| Text that cannot be decoded, such as the unpaired surrogate `\ud800` | `JsonException` | `JsonException`, but only for a node parsed from JSON text. A string set in code does not throw |
| A .NET object or list added directly as a `JsonValue` | Does not apply | `JsonException`. Use `JsonSerializer.SerializeToNode` to build it |
| A [function](context.md#functions) or [library](context.md#libraries) in the context, when the language does not support it | `ArgumentException` | `ArgumentException` |
| Your cancellation token was cancelled | `OperationCanceledException` | `OperationCanceledException` |

`EvaluateString` never reads JSON, so of these it throws only the last two.

Invalid options throw `ArgumentOutOfRangeException`.

## The path

`Path` starts at the document you passed in, and is always `$` for `EvaluateString`. It has the format of `JsonNode.GetPath()` in .NET 10, on every .NET version. A name with a space, for example, is written as `$['first name'].x`.

It is meant for people to read. It is not an [RFC 9535](https://www.rfc-editor.org/rfc/rfc9535) Normalized Path, and names are not escaped, so some paths are ambiguous:

| Property name | Path |
|---|---|
| `it's` | `$['it's']` |
| The empty name | `$.` |
| A name with a line break | `$['...']` with a raw line break inside |
