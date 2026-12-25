# Security

Expressions are code. Each JavaScript expression runs in a new Jint engine with [limits](javascript.md#limits) and no host or .NET access except the [C# functions](javascript.md#c-functions) you add, but **an expression can still end the process it runs in**.

## If you don't trust the authors

If people you don't control can write expressions:

- Run the evaluation in a separate process or container with a memory cap.
- Stop that process from outside at a deadline, and restart it if it ends.
- Keep the default limits, or set tighter ones.
- Pass only the data the author may see. Every expression can read all of it, and can list the names.
- Limit the size of a document, and how many you evaluate at once.
- Don't use a function to restrict them, whether from [`WithFunction`](syntax.md#functions) or [C#](javascript.md#c-functions), because an expression can replace it. Never build one from their text: see [Template injection](#template-injection).
- Don't use the [engine settings that remove limits](javascript.md#settings-to-avoid-with-untrusted-authors).

Jint is not an operating system security boundary. The limits stop ordinary mistakes, not a determined attacker. To report a way past them, see [SECURITY.md](../SECURITY.md).

## Template injection

A marker runs wherever it appears in a document, or in a string you pass to `EvaluateString`. The text of a `WithFunction` function is code too. So text typed by a user must never become part of any of them.

**Put user text in the context with `WithData` instead.** Here the user typed `${{ customer.email }}` as their gift message, and it is stored in `order.giftMessage`:

```csharp
JsonNode? result = evaluator.EvaluateJson(
    """
    {
        "message": "${{ order.giftMessage }}"
    }
    """,
    expressionContext);
```

The message stays plain text:

```json
{
    "message": "${{ customer.email }}"
}
```

If you pasted the message into the JSON text instead, or passed it to `EvaluateString`, it would be evaluated and reveal the email address.

**Never evaluate a result again.** The library [never does](syntax.md#results-are-not-evaluated-again), and that is why a marker inside your data stays plain text.

**If you must merge user text into a document or a string, check it first.** `ContainsExpression` returns `true` for any text that contains `${{`:

```csharp
if (JsonExpressionSyntax.ContainsExpression(giftMessage))
{
    throw new ArgumentException("The gift message cannot contain '${{'.", nameof(giftMessage));
}
```

## Logging and sensitive data

Log the path, the language and the type of the inner exception:

```csharp
catch (JsonExpressionException exception)
{
    logger.LogWarning(
        "A template failed at {Path} in the {Language} language: {InnerException}",
        exception.Path,
        exception.Language,
        exception.InnerException?.GetType().Name);
}
```

The exception's own `Message` never holds context data. Be careful with the other parts, and don't show them to end users:

| Part | What it can hold |
|---|---|
| `Expression` | The author's text |
| `InnerException.Message` | Your data. For example, `${{ null[customer.name] }}` fails with `Cannot read properties of null (reading 'Ana')`. Also the message of an exception from your own [C# function](javascript.md#c-functions) |
| `JavaScriptErrorException.ErrorName` | Any text the author chose |
| `Path` and `Message` | Property names from the document |
| `ToString()` | Everything in the inner exception's message |

Paths and messages can also contain line breaks. Use structured logging, or remove control characters, so that they cannot fake a log entry.

## Resource limits

Each JavaScript expression has its own [limits](javascript.md#limits). `JsonExpressionEvaluatorOptions` adds two for each call, whether you pass a document or one string:

| Option | Default | What it limits |
|---|---|---|
| `DocumentTimeout` | 30 seconds | The time for the whole call. At most about 49 days, or `Timeout.InfiniteTimeSpan` for no limit |
| `MaxOutputLength` | 16,777,216 characters | The text that all expressions produce together. The document's own text does not count |

Pass the options, and your cancellation token, like this:

```csharp
JsonExpressionEvaluatorOptions options = new()
{
    DocumentTimeout = TimeSpan.FromSeconds(5),
};
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(), options);

JsonNode? result = evaluator.EvaluateJson(json, expressionContext, cancellationToken);
```

The limits have gaps:

- **Time:** limits are checked between steps, so one long built-in call can run past them. It is reported as a timeout when it returns.
- **Memory:** one built-in call can use far more than `MemoryLimitBytes`. If the process runs out, .NET throws `OutOfMemoryException`, which the library does not wrap. Let the process end, and start a new one.
- **Other languages:** if a language ignores cancellation, `DocumentTimeout` is noticed only when the next expression starts. It is not reported if the last expression is the slow one.

## Context binding

Every JavaScript expression converts the whole context to JavaScript values, even the parts it does not read. This counts against `ExpressionTimeout`, but not against `MemoryLimitBytes`.

Pass only the data the document needs. If the context is too large to convert in time, every expression fails.

## Concurrent use

You can share one evaluator, and one JavaScript language, between threads.

The document and the context data are read without being copied, so don't change them while an evaluation is running. Don't cache results by `ExpressionContext` instance either, because the data inside it can change later.
