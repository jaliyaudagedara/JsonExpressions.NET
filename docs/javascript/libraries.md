# JavaScript libraries

[`WithLibrary`](../context.md#libraries) takes a JavaScript library file as it was published. You don't need to change it. The examples use the [example data](../syntax.md#example-data).

```csharp
private static readonly ExpressionLibrary _moment = ExpressionLibrary.FromFile("moment.min.js");
private static readonly ExpressionLibrary _lodash = ExpressionLibrary.FromFile("lodash.min.js");
```

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("order", order)
    .WithLibrary("moment", _moment)
    .WithLibrary("lodash", _lodash);
```

| Expression | Result |
|---|---|
| `${{ moment.utc(order.placedAt).format('DD MMM YYYY') }}` | `"22 Dec 2026"` |
| `${{ lodash.sumBy(order.items, 'quantity') }}` | `3` |

## Which files work

Use the UMD or CommonJS file, often named `.min.js`. It must be one file that gives its library through `module.exports`. Moment, Lodash and Day.js work.

- **ES modules don't work.** Those are files that use `import` or `export`.
- **`require` is not defined.** For a plugin that needs it, join the two files with `FromText`. This makes `moment.tz` work:

  ```csharp
  ExpressionLibrary.FromText(momentText + "\nvar require = () => module.exports;\n" + momentTimezoneText)
  ```

- **A file can't start with a `#!` line.** Remove that line first.
- **There is no browser or Node.js.** A library that needs `document`, `fetch` or `process` fails when it uses it.

## Loading from a URL

Saving the file with your app is safer. If you need to load it from a URL, download the text once, when your app starts:

```csharp
string momentText = await httpClient.GetStringAsync("https://cdn.jsdelivr.net/npm/moment@2.31.0/min/moment.min.js");
ExpressionLibrary moment = ExpressionLibrary.FromText(momentText);
```

- **Put an exact version in the URL,** so that an update can't change the code your app runs.
- **You run whatever the server sends,** and it can read the whole context. Use only a server you trust.
- **If the download fails, you have no library.** Decide what your app does then.

The [sample](../../samples/JsonExpressions.NET.Samples/ExternalLibrarySample.cs) shows this, but with the latest version.

## When a library runs

- **Only when an expression reads its name.** An expression that doesn't use the library doesn't run it.
- **Once in each expression that uses it.** Nothing is kept for the next expression.
- **Functions can use libraries,** when they are called.
- **An expression can declare the same name.** That replaces the library for this expression only.
- **Don't name a library after a JavaScript built-in,** such as `Object` or `JSON`. It replaces the built-in, and can break itself.

## Speed

The file is read once and parsed once, but the library's code runs again in every expression that uses it. Rough times for one small expression, on a 16-core PC:

| Library | One at a time | 16 at once | 16 at once, server garbage collection |
|---|---|---|---|
| Day.js | 1 to 3 ms | 2 ms | 1 ms |
| Moment | 4 to 10 ms | 30 to 50 ms | 7 to 10 ms |
| Lodash | 4 to 9 ms | 80 to 95 ms | 17 to 22 ms |

- **Create each `ExpressionLibrary` once.** A new one is parsed again, and each parsed one stays in memory: about 3 MB for Lodash.
- **Choose a small library,** such as Day.js instead of Moment. For one or two small helpers, use [`WithFunction`](functions.md).
- **On a busy server, limit how many evaluations run at once,** and try [server garbage collection](https://learn.microsoft.com/dotnet/standard/garbage-collection/workstation-server-gc). With 128 Lodash expressions at once and default options, one reached the 2 second `ExpressionTimeout` only because the server was busy.

## Limits

Loading counts against the [limits](options.md#limits) of the expression that uses the library. These fit easily in the defaults, but check them if you set lower limits:

| | `MaxStatements` | `MemoryLimitBytes` |
|---|---|---|
| Default | 100,000 | 32 MiB |
| Moment needs about | 2,000 | 1.2 MiB |
| Lodash needs about | 10,500 | 1.8 MiB |

If a limit is too low, the error is the same as for any other expression, and doesn't name the library. The startup check [below](#when-a-library-fails) finds this too.

## When a library fails

| Problem | What fails |
|---|---|
| The text is not valid JavaScript, or is an ES module | Every expression |
| The library throws while it loads, or has no exports | Only expressions that read its name |

Both give a `JsonExpressionException`, whose inner `ArgumentException` names the library. An expression can cause the second one itself, for example by replacing `Array` before it uses Lodash.

Lodash also needs two engine options at their defaults: it fails with `Strict` on, or with `StringCompilationAllowed` off.

**Check your libraries when your app starts.** Run an expression that reads each one. It also parses them, so your first real expression is faster:

```csharp
evaluator.EvaluateString("${{ [typeof moment, typeof lodash] }}", expressionContext); // throws if a library is broken
```
