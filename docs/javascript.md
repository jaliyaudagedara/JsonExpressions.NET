# JavaScript expressions

`JsonExpressions.NET.JavaScript` runs expressions with [Jint](https://github.com/sebastienros/jint#readme). Expressions can use everything Jint supports, within the [limits](#limits).

There are no host APIs: no `console`, `setTimeout`, `fetch`, `require`, file system or .NET access. You can add your own [JavaScript functions](#functions) and [C# functions](#c-functions).

How to write a marker is in [syntax.md](syntax.md). The examples here use its [example data](syntax.md#example-data).

## Numbers

**A number you only read keeps its exact text. A number you compute follows JavaScript's rules.**

| Expression | Result | Why |
|---|---|---|
| `${{ order.items[0].price }}` | `10.10` | Only read |
| `${{ order.items[0].price * 2 }}` | `20.2` | Computed |
| `${{ 'Price: ' + order.items[0].price }}` | `"Price: 10.1"` | Turning a number into text is computing |

Passing a number on, for example with `find`, `map` or a new object, is still only reading it.

### Large integers

JavaScript numbers are exact only up to 9007199254740991. A larger integer, positive or negative, is given to the expression as a `BigInt`, so it stays exact:

| Expression | Result |
|---|---|
| `${{ order.id }}` | `12345678901234567890` |
| `${{ order.id + 1n }}` | `12345678901234567891` |
| `${{ order.id + 1 }}` | `TypeError`: JavaScript cannot mix a `BigInt` and a number |
| `${{ Number(order.id) }}` | `12345678901234567000`: digits are lost |
| `${{ JSON.stringify(order.id) }}` | `TypeError`: JavaScript cannot stringify a `BigInt` |

Two kinds of number are not given as a `BigInt`: an integer of more than 1,000 digits, and a large value written with a decimal point or an exponent. They are still exact when only read, but computing with them can lose digits or give `null`.

## Building text

`${{ }}` and `${ }` look alike, but they are different things:

| | Who reads it | Where it works |
|---|---|---|
| `${{ expr }}` | This library | In a JSON string value |
| `${ expr }` | JavaScript, in a [template literal](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Template_literals) | Only between backticks, inside a marker |

So `"${customer.name}"` on its own is plain text, and stays unchanged.

These two give the same result, `"2 items for Ana"`:

```text
"${{ order.items.length }} items for ${{ customer.name }}"
"${{ `${order.items.length} items for ${customer.name}` }}"
```

Use the first for plain text. Use the second when you are already inside a larger expression.

They differ for numbers such as prices, because a template literal turns the number into text in JavaScript:

| String value | Result |
|---|---|
| `"Price: ${{ order.items[0].price }}"` | `"Price: 10.10"` |
| ``"${{ `Price: ${order.items[0].price}` }}"`` | `"Price: 10.1"` |

A template literal inside another one is a syntax error: see [the scanner's limits](syntax.md#known-limits-of-the-scanner).

## Context data

Each expression gets its own copy of the context, as plain JavaScript values. Changes it makes are not seen by your code or by the next expression.

- A missing property is `undefined`, so `customer.phone` gives `null` and `customer.phone.number` is a `TypeError`. Use `?.` and `??` as usual.
- A missing property with the name of a built-in member, such as `constructor`, or `values` on an array, reads as that function, and `??` does not catch it. If your data may lack such a field, check first: `${{ Object.hasOwn(order, 'constructor') ? order.constructor : null }}`.
- An unknown name is a `ReferenceError`.
- If an object has the same key twice, the last value wins.

These problems in the context fail every expression, even one that does not read the value:

- a value nested more than 64 levels deep (change this with `Json.MaxParseDepth` in [`ConfigureEngine`](#configureengine), where 0 means 64);
- a value that cannot be written as JSON, such as `NaN`;
- a [reserved name](#reserved-names);
- a [function](#functions) whose text is not valid.

Large contexts take time to copy: see [security.md](security.md#context-binding).

### Reserved names

JavaScript already uses these names, so they cannot be context names:

- `this`, `true`, `false`, `null`, `undefined`, `NaN`, `Infinity` and `__proto__`;
- `break`, `case`, `catch`, `class`, `const`, `continue`, `debugger`, `default`, `delete`, `do`, `else`, `enum`, `export`, `extends`, `finally`, `for`, `function`, `if`, `import`, `in`, `instanceof`, `new`, `return`, `super`, `switch`, `throw`, `try`, `typeof`, `var`, `void`, `while` and `with`.

If you turn on `Strict` in [`ConfigureEngine`](#configureengine), also avoid `implements`, `interface`, `let`, `package`, `private`, `protected`, `public`, `static` and `yield`. Using data or a function with one of those names is then a `SyntaxError`.

## Functions

[`WithFunction`](syntax.md#functions) takes the text of one JavaScript function, with no argument, one or several:

```csharp
ExpressionContext expressionContext = new ExpressionContext()
    .WithData("order", order)
    .WithData("taxRate", 0.15)
    .WithFunction("today", "() => new Date().toISOString().slice(0, 10)")
    .WithFunction("roundMoney", "value => Math.round(value * 100) / 100")
    .WithFunction(
        "lineTotal",
        """
        (item, taxRate) => {
            const net = item.price * item.quantity;
            return roundMoney(net * (1 + taxRate));
        }
        """);
```

| Expression | Result |
|---|---|
| `${{ today() }}` | The current date in UTC, such as `"2026-12-24"` |
| `${{ roundMoney(order.items[0].price) }}` | `10.1` |
| `${{ lineTotal(order.items[0], taxRate) }}` | `23.23` |

To call a function:

- **Always write the `()`,** also when it takes no argument. `${{ today }}` is an error.
- **Pass it the data it needs,** as in `lineTotal(order.items[0], taxRate)`. A function can also read `order` from the context directly, but avoid that: it fails wherever the context has no `order`, and the call doesn't show that it needs one.
- **Pass every argument.** A missing one is `undefined`, not an error, so `${{ lineTotal(order.items[0]) }}` gives `null`.
- **Put fixed values in `WithData`,** like `taxRate`.

To write one:

- **Write an arrow function or a `function`.** Expressions use the name you give `WithFunction`, not one in the text.
- **Don't end it with `;`.** That is a syntax error.
- **Avoid `async`.** The result is a `Promise`, which gives its value only when it is the whole result of the expression.
- **Functions can call each other,** in any order. They can use the context only when they are called, not while they are created.
- **Nothing is kept between expressions.** Each expression creates its own functions, so a value that a function stores is gone in the next one. For a document with very many expressions, add only the functions it needs.
- **An expression can declare the same name.** That replaces the function for this expression only. So `const lineTotal = lineTotal(order.items[0], taxRate)` is a `ReferenceError`: use another name.

Text that is not a function fails every expression with a `JsonExpressionException`, whose inner `ArgumentException` names the function. An error inside a function that an expression calls is the same as an error in the expression.

**Check your functions when your app starts.** `WithFunction` doesn't check the text, so a typo is found only when the first expression runs. Run a small one yourself, and a broken function throws straight away:

```csharp
evaluator.EvaluateString("${{ null }}", expressionContext); // throws if a function's text is broken
```

## Result conversion

Results become JSON by the rules of [`JSON.stringify`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/JSON/stringify), except that a `BigInt` is allowed and a function as the whole result is an error:

| Result | JSON |
|---|---|
| `undefined` | `null` |
| A function, as the whole result | An error. Add `()` to call it |
| `undefined`, a function or a symbol inside an object | Left out |
| `undefined`, a function or a symbol inside an array | `null` |
| `NaN`, `Infinity` | `null` |
| A number or a `BigInt` | See [Numbers](#numbers) |
| A `Date` | Its ISO 8601 text |
| A `Promise` | The value it resolves to. A rejection is an error |

These results are errors:

- an object that contains itself;
- a `BigInt` of more than about 10,000 digits;
- text with an unpaired surrogate;
- a result longer than `MaxResultLength`;
- a result that makes the document more than 64 levels deep.

## Errors

A failed expression throws a [`JsonExpressionException`](errors.md). Its inner exception gives the cause:

| Inner exception | Cause |
|---|---|
| `JavaScriptErrorException` | The expression threw an error, its `Promise` was rejected, or it went past `MaxRecursionDepth` (a `RangeError`) |
| `TimeoutException` | The expression took longer than `ExpressionTimeout`, even if it gave a value |
| `StatementsCountOverflowException` | It went past `MaxStatements` |
| `MemoryLimitExceededException` | It went past `MemoryLimitBytes` |
| `InsufficientExecutionStackException` | The expression's source is nested too deeply |
| `InvalidOperationException` | The result is too long, makes the document more than 64 levels deep, or holds an unpaired surrogate or a `BigInt` that is too long. Also thrown for `import()`, because modules are off, and when the result is a function |
| `JsonException` | The result on its own is nested more than 64 levels deep |
| `ArgumentException` | A context value, function or name cannot be used in JavaScript. The message names the context entry. The mistake is in your code, not in the expression |
| Any type | Your own [C# function](#c-functions) threw it. It is passed on unchanged, with its message |

`JavaScriptErrorException.ErrorName` is the error's name, such as `TypeError`, or `null` if the thrown value was not an `Error`. Its message is cut to 1,024 characters.

`StatementsCountOverflowException` and `MemoryLimitExceededException` are Jint's own types. Jint's `JavaScriptException`, `PromiseRejectedException` and `RecursionDepthOverflowException` are never passed on, because they hold the whole thrown value or call stack.

## Limits

Set these in `JavaScriptExpressionLanguageOptions`. Each expression gets its own:

| Option | Default | What it limits |
|---|---|---|
| `ExpressionTimeout` | 2 seconds | The total time: creating the context's functions, copying its data, running the script, waiting for a `Promise` and converting the result. At most about 24.8 days, never infinite |
| `MaxStatements` | 100,000 | Statements run by the script, and again by the result conversion |
| `MemoryLimitBytes` | 32 MiB | Memory used by the script, and again by the result conversion. Approximate, and copying the context's data does not count |
| `MaxRecursionDepth` | 256 | How many times one function can be on the call stack at once |
| `MaxResultLength` | 4,194,304 characters | The result's JSON text |

- Creating each function in the context has its own `MaxStatements` and `MemoryLimitBytes`.
- One long built-in call can run past the limits: see [security.md](security.md#resource-limits), which also has the limits for each call to the evaluator.
- Each regular expression match gets up to `ExpressionTimeout`, counted from when the match starts. So an expression can take longer than `ExpressionTimeout`, but it still fails with a timeout. `DocumentTimeout` and your cancellation token do not interrupt a match.
- Returning a large part of the context can reach `MemoryLimitBytes`.

## Fixed settings

These have no option of their own. Only `ConfigureEngine` can change them:

- .NET access is off.
- The culture is invariant, and the time zone is UTC for `Date` and `Temporal`.
- `Atomics.wait` is disabled.
- The stack-overflow guard is on. It stops most runaway recursion, not all, and a stack overflow ends the process: see [security.md](security.md).

`Intl.DateTimeFormat` is an exception: it uses the host's time zone unless you pass `timeZone: 'UTC'`. `toLocaleString`, `toLocaleDateString` and `toLocaleTimeString` on a `Date` do use UTC.

## ConfigureEngine

`ConfigureEngine` gives you Jint's own `Options`, after the library has set its defaults. This formats numbers the German way:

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

### C# functions

To let expressions call a C# function, register it with Jint's `Configure`:

```csharp
using Jint;

Func<string, string> formatSku = sku => sku.Replace("-", "", StringComparison.Ordinal);
JavaScriptExpressionLanguageOptions options = new()
{
    ConfigureEngine = engineOptions => engineOptions.Configure(engine => engine.SetValue("formatSku", formatSku)),
};
```

`${{ formatSku(order.items[0].sku) }}` now gives `"PEN01"`.

- Every expression can call it, so register only what every author may use.
- It can run on several threads at once, so it must be thread-safe.
- Take and return only simple types such as `string`, `double` and `bool`. A returned .NET object is live: expressions can read its public members, call its methods and change it. A function that takes a `JsonNode` fails when it is given an object from the context.
- Jint converts arguments, sometimes silently: for an `int`, `2.7` becomes `3` and a missing argument becomes `0`.
- No limit or cancellation can interrupt it. Time is checked after it returns, and memory only when another statement runs after it.
- An exception it throws becomes the inner exception unchanged, so keep sensitive data out of the message.
- If the context has data or a function with the same name, that replaces it, without an error.

This is only for C# functions. Jint cannot run a script inside `Configure`: for JavaScript functions, use [`WithFunction`](#functions).

### Settings to avoid with untrusted authors

These remove a limit or open access:

| Setting | Effect |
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
