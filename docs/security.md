# Security

Expressions are code. **An expression can still end the process it runs in,** even with limits.

This page applies to every language. What an expression can reach, and the limits it runs under, depend on the language: see [JavaScript](javascript/options.md).

## If you don't trust the authors

If people you don't control can write expressions:

- Run the evaluation in a separate process or container with a memory cap.
- Stop that process from outside at a deadline, and restart it if it ends.
- Keep the default limits, or set tighter ones.
- Pass only the data the author may see. Every expression can read all of it, and can list the names.
- Limit the size of a document, and how many you evaluate at once.
- Don't use a function or a library to restrict them, even one from [`WithFunction`](context.md#functions) or [`WithLibrary`](context.md#libraries), because an expression can replace it. Never build one from their text: see [Template injection](#template-injection).
- Don't use engine options that remove limits, such as [these for JavaScript](javascript/options.md#options-to-avoid-with-untrusted-authors).

The library is not an operating system security boundary. The limits stop ordinary mistakes, not a determined attacker. To report a way past them, see [SECURITY.md](../SECURITY.md).

## Template injection

A marker runs wherever it appears in a document, or in a string you pass to `EvaluateString`. The text of a function or a library is code too. So text typed by a user must never become part of any of them.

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
| `InnerException.Message` | Your data. For example, `${{ null[customer.name] }}` fails with `Cannot read properties of null (reading 'Ana')`. |
| Other properties of the inner exception | Text the author chose, such as [JavaScript's `ErrorName`](javascript/README.md#errors) |
| `Path` and `Message` | Property names from the document |
| `ToString()` | Everything in the inner exception's message |

Paths and messages can also contain line breaks. Use structured logging, or remove control characters, so that they cannot fake a log entry.

## Resource limits

Each call to the evaluator has [two limits](evaluating.md#options), and a language can add its own for each expression, such as [JavaScript's](javascript/options.md#limits).

The limits have gaps:

- **Time:** limits are checked between steps, so one long built-in call can run past them. It is reported as a timeout when it returns.
- **Memory:** one built-in call can use far more than a language's memory limit. If the process runs out, .NET throws `OutOfMemoryException`, which the library does not wrap. Let the process end, and start a new one.
- **Cancellation:** if a language ignores cancellation, `DocumentTimeout` is noticed only when the next expression starts. It is not reported if the last expression is the slow one.
