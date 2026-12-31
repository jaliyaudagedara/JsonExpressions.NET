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

## Testing a document

Evaluate it with example data, and compare the result with the JSON you expect: `JsonNode.DeepEquals(result, JsonNode.Parse(expectedJson))`.

Use example data for each case of a condition, because some mistakes show only when that code runs. A wrong variable name, such as `custmer.name`, throws an exception. A wrong property, such as `customer.nme`, gives `null`, so check the result too.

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
| `DocumentTimeout` | 30 seconds | The time to evaluate one document. In C#, the first time also compiles the expressions |
| `MaxOutputLength` | 16,777,216 characters | The length of all results of one evaluation together |

If a document passes a limit, you get a [`JsonExpressionException`](errors.md).

The limits for a single expression are options of the language: [JavaScript](javascript/options.md), [C#](csharp/options.md).

## Cancellation

Each method takes a `CancellationToken` as its last argument. When it is cancelled, you get an `OperationCanceledException`.

A C# expression can't be stopped while it runs. The timeout and the token take effect when it ends. Compiling a very complex expression can also take longer than the timeout.
