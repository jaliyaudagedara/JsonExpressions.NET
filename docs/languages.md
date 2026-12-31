# Writing a language

A language is a class that implements `IExpressionLanguage`, from the `JsonExpressions.NET.Core` package. This one reads a variable and gives its text in upper case:

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;

public sealed class UpperCaseLanguage : IExpressionLanguage
{
    public string Name => "UpperCase";

    public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!context.Variables.TryGetValue(expression, out JsonNode? value))
        {
            throw new KeyNotFoundException("The context has no variable with this name.");
        }

        return JsonValue.Create(value?.ToString().ToUpperInvariant());
    }

    public void Validate(string expression, IReadOnlySet<string> variableNames, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!variableNames.Contains(expression))
        {
            throw new KeyNotFoundException("The context has no variable with this name.");
        }
    }
}
```

Give it to the evaluator:

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithString("name", "John Doe");
JsonExpressionEvaluator evaluator = new(new UpperCaseLanguage());

JsonNode? result = evaluator.EvaluateJson("""
    {
        "greeting": "Hi ${{ name }}"
    }
    """, expressionContext);

Console.WriteLine(result);
```

This prints:

```json
{
  "greeting": "Hi JOHN DOE"
}
```

To register it in the services of your app, call `services.AddJsonExpressions(serviceProvider => new UpperCaseLanguage())`. The lambda must return your class, not an `IExpressionLanguage`.

## Rules

- Your class must be thread-safe.
- `expression` is the text between `${{` and `}}`, without the spaces around it.
- Don't change the context or the variables.
- Return a new node, or `null` for a JSON null.
- Throw an exception if the expression fails. The app gets it as the inner exception of a `JsonExpressionException`.
- `Validate` checks an expression without running it. Throw an exception if it has a mistake, and never refuse an expression that `Evaluate` can run.
- Stop when the cancellation token is cancelled, and throw an `OperationCanceledException`. The app gets one too, or a `JsonExpressionException` if the time limit has passed.
- `GetValue<double>()` can lose digits of a number. Its JSON text has all of them: `value.ToJsonString()`.

## The end of a marker

A marker ends at the first `}}` that isn't in quotes (`'`, `"` or `` ` ``) or inside `{ }`. If your language has comments or other quotes, also implement `FindExpressionEnd` of `IExpressionLanguage`. In the example above, a name has no quotes or braces, so the first `}}` is the end:

```csharp
public int FindExpressionEnd(string code)
{
    return code.IndexOf("}}", StringComparison.Ordinal);
}
```

`code` is the text after the `${{`. It can go on after the `}}`, or stop before it. Return the index of the `}}`, or -1 if there is none or you can't read the code.

## Functions

If your language has functions, write a builder that implements `IExpressionLanguageBuilder`:

- `AddFunctions` keeps the name and the text of a function. One overload takes a single function, and one takes several.
- `Build()` checks the functions and creates the language. If a function is wrong, throw an `InvalidOperationException` that names it. Return your own class, so that you can register the language.
- After `Build()`, `AddFunctions` throws an `InvalidOperationException`.
