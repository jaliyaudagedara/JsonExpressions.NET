# Errors

If an expression fails, you get a `JsonExpressionException`. It says where the expression is, and its inner exception says why it failed:

```csharp
try
{
    evaluator.EvaluateJson("""
        {
            "phone": "${{ customer.phone.number }}"
        }
        """, expressionContext);
}
catch (JsonExpressionException exception)
{
    Console.WriteLine($"Path: {exception.Path}");
    Console.WriteLine($"Expression: {exception.Expression}");
    Console.WriteLine($"Cause: {exception.InnerException?.Message}");
}
```

The [example data](example-data.md) has no `phone`. In JavaScript, this prints:

```text
Path: $.phone
Expression: customer.phone.number
Cause: Cannot read properties of undefined (reading 'number')
```

In C#, this prints:

```text
Path: $.phone
Expression: customer.phone.number
Cause: Cannot read 'number': the value before it is null or missing. Use '?.' to get null instead.
```

- If a `${{` is not closed, or has nothing in it, there is no inner exception, and `Language` is `null`. The `Message` says what is wrong, and `Expression` is the whole string.
- `EvaluateJson` and `EvaluateNode` can also throw a [`JsonException`](#text-that-is-not-json). Catch both if other people write the JSON.
- `Language` is the name of the language, `JavaScript` or `C#`.
- After a timeout, the inner exception is a `TimeoutException`. If the whole evaluation took too long, the `Message` starts with `The evaluation did not finish`. If the JSON could not be read in time, `Path` is `$` and `Expression` is empty.
- The inner exception can contain [your data](security.md#your-data-in-exceptions).

See also the errors of [JavaScript](javascript/README.md#errors) and [C#](csharp/README.md#errors) expressions.

## A function or library that is wrong

`Build()` throws an `InvalidOperationException` for the first function or library that is wrong. Its message says which one, and its inner exception says why:

| | JavaScript | C# |
|---|---|---|
| The function | `value => Math.round(value *) / 100` | `(decimal value) => Math.Round(value *, 2)` |
| `Message` | `JavaScript cannot use the function 'roundMoney'.` | `C# cannot use the function 'RoundMoney'.` |
| `InnerException.Message` | `Unexpected token ')' (1:28)` | `CS1525 at 1:38: Invalid expression term ','` |

`1:28` and `1:38` are the line and the column in the text of the function.

A name that is used twice is an error too. Its inner exception is an `ArgumentException`.

## Text that is not JSON

`EvaluateJson` and `WithJson` throw a `JsonException`, from System.Text.Json, when the text is not valid JSON. With `EvaluateJson`, the code in a marker [can have a plain `"` and line breaks](syntax.md#an-expression-over-several-lines).

If a brace or quote in that code is not closed, the exception has the line and the position of its `${{`, counted from 0. Look at the inner exception too. It is the first error in the JSON, and can be the real cause, such as a comma too many.

The same property name twice in an object is an error too, also in `EvaluateNode`.

For a single string, use `EvaluateString` or `WithString`.

## JSONEXPR001: a string can be JSON or plain text

In C#, a string can be used as a `JsonNode`: `JsonNode name = "John Doe";`. `WithNode` and `EvaluateNode` don't accept one, because it isn't clear whether you mean JSON or plain text:

```text
expressionContext
    .WithNode("customer", """{ "name": "John Doe" }""");

error JSONEXPR001: A string can be JSON or plain text. Use WithJson for JSON text, or WithString for plain text.
```

C# would make this one string, and `customer.name` would find nothing. So use the methods that end with `Json` for JSON text, and those that end with `String` for plain text.

The check is a C# analyzer in the package, so it doesn't run if your app turns analyzers off. It also doesn't see a string that became a `JsonNode` in another method, a property or a dictionary. For JSON text, use `JsonNode.Parse(json)` there.

If you do mean plain text, a cast says so: `.WithNode("name", order["name"] ?? (JsonNode)"unknown")`.
