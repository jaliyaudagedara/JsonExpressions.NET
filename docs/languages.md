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

Before you write a real one, read the XML docs of [`IExpressionLanguage`](../src/JsonExpressions.NET.Core/IExpressionLanguage.cs). They have the rules for numbers, threads, cancellation, results and exceptions.

This language has no functions, so the evaluator throws an `ArgumentException` for a context that has any. To support [`WithFunction`](syntax.md#functions):

- implement `SupportsFunction`, and return `true` for each function you can call. `Source` is `null` for one that was not given as text: return `false`, unless you can call it another way;
- in `Evaluate`, make every function in `context.Functions` callable by its name;
- throw for text that is not a function in your language, and name the function in the message.

`SupportsFunction` runs outside `DocumentTimeout`, and the caller gets its exceptions unwrapped, so return quickly and don't throw. If your language wraps another one, forward the call to it.

Three more things to know:

- **Quotes work the same in every language.** Core [finds the end of a marker](syntax.md#finding-the-end-of-a-marker) before your language runs, so `${{ it's }}` is always a syntax error: its quote never closes.
- **Core turns results into text.** When a marker has text around it, Core converts your result by [these rules](syntax.md#interpolation-text).
- **Your exception's message may be logged.** Keep data values out of it where you can.
