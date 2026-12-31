# Evaluating

A `JsonExpressionEvaluator` evaluates the expressions in a document or a string:

```csharp
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
JsonNode? result = evaluator.EvaluateJson(json, expressionContext);
```

For C# expressions, use a `CSharpExpressionLanguage`. The result is a new `JsonNode`. It is `null` if the result is a JSON null.

| Method | You pass |
|---|---|
| `EvaluateJson` | JSON text |
| `EvaluateNode` | A `JsonNode` you already have |
| `EvaluateString` | One string value, such as `Hi ${{ customer.name }}` |

If an expression fails, they throw a [`JsonExpressionException`](errors.md).

Create one evaluator and reuse it. It is thread-safe. Don't change the document or the variables while it runs.

To check a document before you save it, evaluate it with example data.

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
| `DocumentTimeout` | 30 seconds | The time of one evaluation. In C#, the first one also compiles the expressions |
| `MaxOutputLength` | 16,777,216 characters | The length of all results of one evaluation together |

The limits for a single expression are options of the language: [JavaScript](javascript/options.md), [C#](csharp/options.md).

## Cancellation

Each method takes a `CancellationToken` as its last argument.

A C# expression can't be stopped while it runs. The timeout and the token take effect when it ends.
