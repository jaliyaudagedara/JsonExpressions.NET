# JavaScript options

```csharp
JavaScriptExpressionLanguageOptions options = new()
{
    ExpressionTimeout = TimeSpan.FromMilliseconds(500),
    MaxMemoryBytes = 8 * 1024 * 1024,
};
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
```

These options are limits for one expression:

| Option | Default | What it limits | Inner exception |
|---|---|---|---|
| `ExpressionTimeout` | 2 seconds | Its time | `TimeoutException` |
| `MaxStatements` | 1,000,000 | The number of statements it runs. Each call of a function counts too, also in `map` and `sort` | `StatementsCountOverflowException` of Jint |
| `MaxMemoryBytes` | 32 MiB | The memory it allocates, approximately, with the variables it reads. Memory that it no longer uses counts too | `MemoryLimitExceededException` of Jint |
| `MaxRecursionDepth` | 256 | How deep a function can call itself, approximately | `RecursionDepthOverflowException` of Jint |
| `MaxResultLength` | 4,194,304 characters | The length of its result | `InvalidOperationException` |

If an expression passes a limit, you get a [`JsonExpressionException`](../errors.md) with this inner exception.

One call to a built-in function can run past the time limit, or never end, and use much more memory than the limit. Very long code can also run past the time limit, because it is read first.

A variable that an expression reads can need many times the length of its JSON. If it has more than about 1 MB, raise `MaxMemoryBytes`.

`Build()` checks your functions and libraries with at least 1 minute and 256 MiB, even if your limits are lower. So a library that passes this check can still be too large for an expression.

With a builder, pass the options to its constructor: `new JavaScriptExpressionLanguageBuilder(options)`. For ASP.NET Core, see [Options](../aspnet-core.md#options).

## Jint's own options

`ConfigureEngine` gives you the options of Jint. This one sets the time zone:

```csharp
using JsonExpressions.NET;
using JsonExpressions.NET.JavaScript;

JavaScriptExpressionLanguageOptions options = new()
{
    ConfigureEngine = engineOptions =>
        engineOptions.TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland"),
};
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
```

With the [example data](../example-data.md), `${{ new Date(order.placedAt).toLocaleString() }}` gives `"12/22/2026, 10:30:00 PM"`.

- It runs for every expression, so keep it fast and thread-safe.
- It can turn off limits, or open .NET and files to expressions.
