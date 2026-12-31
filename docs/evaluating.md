# Evaluating

A `JsonExpressionEvaluator` evaluates the expressions in a document or a string:

```csharp
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
JsonNode? result = evaluator.EvaluateJson(json, expressionContext);
```

`json` is the text of your document, and `expressionContext` has its [variables](context.md). For C# expressions, use a `CSharpExpressionLanguage`.

The result is a new `JsonNode`. It is `null` if the result is a JSON null.

| Method | You pass |
|---|---|
| `EvaluateJson` | JSON text |
| `EvaluateNode` | A `JsonNode` you already have |
| `EvaluateString` | One string value, such as `Hi ${{ customer.name }}` |

If an expression fails, they throw a [`JsonExpressionException`](errors.md).

To get a class of your app or a single value from the result, use the methods of `System.Text.Json`, such as `result.Deserialize<OrderSummary>(JsonSerializerOptions.Web)` or `result["total"].GetValue<decimal>()`.

Create one evaluator and reuse it. It is thread-safe. Don't change the document or the variables while it runs.

## Validating

To find mistakes without running the expressions, validate the document. Give the names of the variables instead of a context:

```csharp
IReadOnlyList<JsonExpressionError> errors = evaluator.ValidateJson("""
    {
        "firstItem": "${{ order.items[0].name }}",
        "firstPrice": "${{ (order.items[0].price }}",
        "email": "${{ customer.email + }}"
    }
    """, ["order", "customer"]);

foreach (JsonExpressionError error in errors)
{
    Console.WriteLine($"{error.Path}: {error.Message}");
}
```

In JavaScript, this prints:

```text
$.firstPrice: Unexpected end of input (<anonymous>:1:22)
$.email: Unexpected end of input (<anonymous>:1:17)
```

`1:22` is the line and the column in the expression.

| Method | You pass |
|---|---|
| `ValidateJson` | JSON text |
| `ValidateNode` | A `JsonNode` you already have |
| `ValidateString` | One string value |

- If you already have a context, you don't have to type the names: pass `expressionContext.Variables.Keys`.
- If an expression has several mistakes, you get only one of them. Fix it and validate again.
- The list has only mistakes in expressions. If the document is not valid JSON, you get a [`JsonException`](errors.md#text-that-is-not-json) instead.

**An empty list means that no mistake was found. An expression can still fail when it runs.** What is found depends on the language:

| Mistake | Example | JavaScript | C# |
|---|---|---|---|
| Not valid code | `customer.name +` | Found | Found |
| A name that doesn't exist | `custmer.name` | Not found | Found |
| A method that doesn't exist | `customer.name.toUper()` | Not found | Found |
| A property that isn't in your data | `customer.nme` | Not found | Not found |

C# compiles the expressions to validate them. If you then evaluate them with the same evaluator, they are already compiled.

## Testing a document

Evaluate it with example data, and compare the result with the JSON you expect: `JsonNode.DeepEquals(result, JsonNode.Parse(expectedJson))`.

## Options

```csharp
JsonExpressionEvaluatorOptions options = new()
{
    DocumentTimeout = TimeSpan.FromSeconds(5),
};
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(), options);
```

| Option | Default | What it limits |
|---|---|---|
| `DocumentTimeout` | 30 seconds | The time to evaluate or validate one document. In C#, the first time also compiles the expressions |
| `MaxOutputLength` | 16,777,216 characters | The length of all results of one evaluation together |

The limits for a single expression are options of the language: [JavaScript](javascript/options.md), [C#](csharp/options.md).

## Cancellation

Each method takes a `CancellationToken` as its last argument.

A C# expression can't be stopped while it runs. The timeout and the token take effect when it ends. Compiling a very complex expression can also take longer than the timeout.
