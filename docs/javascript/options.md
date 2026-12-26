# JavaScript options

What each expression may use, and how to change it. The examples use the [example data](../syntax.md#example-data).

## Limits

Set these in `JavaScriptExpressionLanguageOptions`. Each expression gets its own:

| Option | Default | What it limits |
|---|---|---|
| `ExpressionTimeout` | 2 seconds | The total time: creating the context's functions, copying its data, running the script with the libraries it uses, waiting for a `Promise` and converting the result. At most about 24.8 days, never infinite |
| `MaxStatements` | 100,000 | Statements run by the script, and again by the result conversion |
| `MemoryLimitBytes` | 32 MiB | Memory used by the script, and again by the result conversion. Approximate, and copying the context's data does not count |
| `MaxRecursionDepth` | 256 | How many times one function can be on the call stack at once |
| `MaxResultLength` | 4,194,304 characters | The result's JSON text |

- Creating each function in the context has its own `MaxStatements` and `MemoryLimitBytes`.
- Parsing a library happens once and does not count towards `ExpressionTimeout`.
- One long built-in call can run past the limits: see [Security](../security.md#resource-limits). Each call to the evaluator has [limits of its own](../evaluating.md#options).
- Each regular expression match gets up to `ExpressionTimeout`, counted from when the match starts. So an expression can take longer than `ExpressionTimeout`, but it still fails with a timeout. `DocumentTimeout` and your cancellation token do not interrupt a match.
- Returning a large part of the context can reach `MemoryLimitBytes`.

## Other defaults

These have no option of their own. Only `ConfigureEngine` can change them:

- .NET access is off.
- The culture is invariant, and the time zone is UTC for `Date` and `Temporal`.
- `Atomics.wait` is disabled.
- The stack-overflow guard is on. It stops most runaway recursion, not all, and a stack overflow ends the process: see [Security](../security.md).

`Intl.DateTimeFormat` is an exception: it uses the host's time zone unless you pass `timeZone: 'UTC'`. `toLocaleString`, `toLocaleDateString` and `toLocaleTimeString` on a `Date` do use UTC.

## Jint engine options (`ConfigureEngine`)

`ConfigureEngine` gives you Jint's own `Options`, after JsonExpressions.NET has set its defaults. This formats numbers the German way:

```csharp
using System.Globalization;

JavaScriptExpressionLanguageOptions options = new()
{
    ConfigureEngine = engineOptions => engineOptions.Culture = CultureInfo.GetCultureInfo("de-DE"),
};
JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
```

`${{ order.items[1].price.toLocaleString() }}` now gives `"4,5"` instead of `"4.5"`.

- It runs once for each expression, possibly on several threads at once, so it must be thread-safe.
- Create any object you give to Jint, such as a constraint, inside it. Never share one between engines.
- To change the time zone, set both `TimeZone` and `Temporal.TimeZoneProvider`.
- `ExpressionTimeout`, `MaxResultLength`, `DocumentTimeout` and your cancellation token always apply. `TimeoutInterval` can only shorten the time.
- Pass your cancellation token to the evaluator, not here.

## Options to avoid with untrusted authors

These remove a limit or open access:

| Option | Effect |
|---|---|
| `MaxStatements(int.MaxValue)`, `LimitMemory(long.MaxValue)` | Turns that limit off |
| `WithoutConstraint(_ => true)` | Removes the statement and memory limits |
| `AgentCanSuspend = true` | Lets `Atomics.wait` block the thread past every limit |
| `Constraints.StackOverflowGuard = false`, `MaxExecutionStackCount` | Turns the stack-overflow guard off |
| `Constraints.RegexTimeout` or `RegexTimeoutInterval` above `ExpressionTimeout` | Lets one regular expression match run past the time limit and cancellation |
| `AllowClr`, `Interop.AllowGetType`, `AllowSystemReflection` | Opens .NET access |
| `EnableModules(path)` | Reads the file system |
| `Modules.RegisterRequire`, a custom `Modules.ModuleLoader` | Lets expressions load whatever the loader gives them |
| `CatchClrExceptions` | Lets expressions catch .NET exceptions and read them as JavaScript errors |
| `ChainClrExceptions` | Can put .NET stack traces into the exception you receive |

## Jint version

The package accepts any Jint 4.x from the version it was built with. Its public API includes `Jint.Options`, so moving to a new Jint major version is a breaking release.
