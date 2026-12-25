# Evaluating

A `JsonExpressionEvaluator` runs the expressions in a document or a string. It works the same way for every language.

## The three methods

| Method | You pass |
|---|---|
| `EvaluateJson` | JSON text |
| `EvaluateNode` | A `JsonNode` you already have |
| `EvaluateString` | One string value, such as `Hi ${{ customer.name }}` |

- **For a whole document as text, use `EvaluateJson`.** The other two never parse JSON: give either one a document as a C# string, and you get one string back, not an object, and no error.
- **Every method returns a new `JsonNode?`.** Read a single value with `GetValue<T>()`, such as `result?.GetValue<int>()`, or call `ToString()` for its text. When an expression gives `null`, you get a C# `null`.
- **A failed expression throws a `JsonExpressionException`.** See [Errors](errors.md).

## Options

`JsonExpressionEvaluatorOptions` sets two limits for each call, whether you pass a document or one string:

| Option | Default | What it limits |
|---|---|---|
| `DocumentTimeout` | 30 seconds | The time for the whole call. At most about 49 days, or `Timeout.InfiniteTimeSpan` for no limit |
| `MaxOutputLength` | 16,777,216 characters | The text that all expressions produce together. The document's own text does not count |

A language can have limits of its own for each expression: see [JavaScript's limits](javascript/options.md#limits).

## Cancellation

Pass your cancellation token as the last argument:

```csharp
JsonExpressionEvaluatorOptions options = new()
{
    DocumentTimeout = TimeSpan.FromSeconds(5),
};
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(), options);

JsonNode? result = evaluator.EvaluateJson(json, expressionContext, cancellationToken);
```

A cancelled token throws an `OperationCanceledException`.

## Using one evaluator from several threads

Create one evaluator and reuse it. You can share it, and its language, between threads.

The document and the context data are read without being copied, so don't change them while an evaluation is running. Don't cache results by `ExpressionContext` instance either, because the data inside it can change later.
