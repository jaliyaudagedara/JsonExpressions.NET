# Writing a language

A language is a class that implements `IExpressionLanguage`: a `Name` and one `Evaluate` method. This one reads a context value by name and gives its text in upper case:

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;

public sealed class UpperCaseLanguage : IExpressionLanguage
{
    public string Name => "UpperCase";

    public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!context.Data.TryGetValue(expression, out JsonNode? value))
        {
            throw new KeyNotFoundException("The context has no value with this name.");
        }

        return JsonValue.Create(value?.ToString().ToUpperInvariant());
    }
}
```

Give it to the evaluator:

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("name", "Ana");
JsonExpressionEvaluator evaluator = new(new UpperCaseLanguage());

JsonNode? result = evaluator.EvaluateJson(
    """
    {
        "greeting": "Hi ${{ name }}"
    }
    """,
    expressionContext);

Console.WriteLine(result);
```

This prints:

```json
{
  "greeting": "Hi ANA"
}
```

## Rules for every language

- **Be thread-safe.** One evaluator can be shared between threads, so `Evaluate` can run several times at once, for the same context or different ones.
- **Don't change the context,** or any node inside its data. They belong to the host.
- **Never silently change a number from the context.** If your language can't hold it exactly, such as a large integer where every number is a double, keep it exact another way or throw. What an expression computes follows your language's own arithmetic.
- **Throw for a name you can't use,** such as one of your reserved words. A name is always an ASCII identifier, and names data, a function or a library, never more than one of them.
- **Return a new node,** or `null` for a JSON null. Core clones a node that already has a parent or is one of the context's values, and may use any other as it is. It must be writable as JSON, and must not make the document more than 64 levels deep.
- **Throw when the result is a function.** `null` is for a null or a missing value.
- **Watch the cancellation token.** It is cancelled when the caller cancels or `DocumentTimeout` passes, and you must then throw an `OperationCanceledException`. If you ignore it, the timeout is noticed only when the next expression starts, and never for the last one.

Two more things to know:

- **Quotes work the same in every language.** Core [finds the end of a marker](syntax.md#finding-the-end-of-a-marker) before your language runs, so `${{ it's }}` is always a syntax error: its quote never closes.
- **Core turns results into text.** When a marker has text around it, Core converts your result by [these rules](syntax.md#interpolation-text).

## Exceptions

When `Evaluate` throws, the caller gets:

| You throw | The caller gets |
|---|---|
| `OperationCanceledException`, after the caller cancelled | `OperationCanceledException` for the caller's token |
| `OperationCanceledException`, after `DocumentTimeout` passed | `JsonExpressionException` with an inner `TimeoutException` |
| `OutOfMemoryException` | The same exception, not wrapped |
| Anything else | `JsonExpressionException` with your exception as its inner exception |

Your exception's message may be logged, so keep data values out of it where you can.

## Functions and libraries

The language above has no functions or libraries, so the evaluator throws an `ArgumentException` for a context that has any. To support [`WithFunction`](context.md#functions):

- implement `SupportsFunction`, and return `true` for each function you can call. `Source` is `null` for one that was not given as text: return `false`, unless you can call it another way;
- in `Evaluate`, make every function in `context.Functions` callable by its name;
- throw for text that is not a function in your language, and name the function in the message. Core does not read the text.

[`WithLibrary`](context.md#libraries) works the same way: implement `SupportsLibrary`, and make every library in `context.Libraries` usable by its name. The host passes one `ExpressionLibrary` to many contexts, so if preparing it is slow, do it once for each instance.

For `SupportsFunction` and `SupportsLibrary`:

- return `true` only for the forms you recognise, never for everything, because a later version can add new ones;
- return quickly and don't throw: they run for each function and library at the start of every call, outside `DocumentTimeout`, and the caller gets their exceptions unwrapped;
- if your language wraps another one, forward the call to it.
