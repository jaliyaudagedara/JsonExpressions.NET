# JavaScript expressions

`JsonExpressions.NET.JavaScript` runs expressions with [Jint](https://github.com/sebastienros/jint#readme). Expressions can use everything Jint supports, within the [limits](options.md#limits).

There are no host APIs: no `console`, `setTimeout`, `fetch`, `require`, file system or .NET access. You can add your own [functions](functions.md) and [libraries](libraries.md).

How to write a marker is in [Syntax](../syntax.md). The examples here use its [example data](../syntax.md#example-data).

| Page | What it covers |
|---|---|
| This page | Writing expressions, and what they give |
| [Functions](functions.md) | Adding your own JavaScript functions |
| [Libraries](libraries.md) | Using a library such as Moment or Lodash |
| [Options](options.md) | Limits, other defaults and Jint's own options |

## Objects and statements

- **Put parentheses around an object.** `"${{ ({a: 1}) }}"` gives `{"a":1}`. Without them, JavaScript reads `{` as the start of a block, and `"${{ {a: 1} }}"` gives `1`.
- **An expression can hold several statements.** End with the value you want: `"${{ var a = 1; a }}"` gives `1`. A declaration has no value of its own, so `"${{ var a = 1; }}"` gives `null`, not an error.

## Choosing the type

A marker on its own [keeps the type](../syntax.md#the-type-of-a-result) the expression returns. To get another type, convert it:

| To get | Write | Result |
|---|---|---|
| The type the value has | `"${{ order.items[0].price }}"` | `10.10` |
| A string | `"${{ String(order.items.length) }}"` | `"2"` |
| A string with two decimals | `"${{ order.items[0].price.toFixed(2) }}"` | `"10.10"` |
| A number from text | `"${{ Number('42') }}"` | `42` |
| A boolean | `"${{ order.items.length > 1 }}"` | `true` |

Two rules to know:

- `String(order.items[0].price)` gives `"10.1"`, because JavaScript drops the last zero. Use `toFixed(2)` to keep it.
- `Boolean('false')` gives `true`, because the text isn't empty. Compare it instead: `value === 'true'`, where `value` is your text.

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
| `${{ expr }}` | JsonExpressions.NET | In a JSON string value |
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

A template literal inside another one works, unless the inner one has an unmatched quote or brace: see [Quotes and braces](#quotes-and-braces).

## Quotes and braces

JsonExpressions.NET [finds the end of a marker](../syntax.md#finding-the-end-of-a-marker) by counting quotes and braces, before JavaScript reads the text. So these forms go wrong:

| Form | Example | What happens |
|---|---|---|
| A quote in a regular expression | `${{ /'/.test(order.giftMessage) }}` | Syntax error |
| A brace in a regular expression | `${{ /}/.test(order.giftMessage) }}` | Syntax error |
| `}}` in a regular expression | `${{ /a}}/.test(order.giftMessage) }}` | The marker ends too early: JavaScript `SyntaxError` |
| A quote or a brace in a comment | `${{ 1 // it's }}`, `${{ 1 /* { */ }}` | Syntax error |
| An unmatched quote or brace in a template literal inside another | ``${{ `${ `it's` }` }}`` | Syntax error |
| An extra `}` | `${{ 1 } }}` | Syntax error |

To avoid them:

- **In a regular expression,** write the character as an escape: `\x27` for `'`, `\x22` for `"`, `\x60` for a backtick, `\x7b` for `{` and `\x7d` for `}`.
- **In a comment,** leave out quotes and braces.
- **Instead of a nested template literal with an unmatched quote or brace,** use a `var` or join strings with `+`.

In JSON text, a backslash must be doubled:

| Where | How to write it |
|---|---|
| JSON text, for `EvaluateJson` | `"${{ /\\x27/.test(order.giftMessage) }}"` |
| A C# verbatim string, for `EvaluateString` or a string you put in a `JsonNode` | `@"${{ /\x27/.test(order.giftMessage) }}"` |

With a single backslash, `\x` is not valid JSON, and `EvaluateJson` throws `JsonException`.

## Context data

Each expression gets its own copy of the context, as plain JavaScript values. Changes it makes are not seen by your code or by the next expression.

- A missing property is `undefined`, so `customer.phone` gives `null` and `customer.phone.number` is a `TypeError`. Use `?.` and `??` as usual.
- A missing property with the name of a built-in member, such as `constructor`, or `values` on an array, reads as that function, and `??` does not catch it. If your data may lack such a field, check first: `${{ Object.hasOwn(order, 'constructor') ? order.constructor : null }}`.
- An unknown name is a `ReferenceError`.
- If an object has the same key twice, the last value wins.

These problems in the context fail every expression, even one that does not read the value:

- a value nested more than 64 levels deep (change this with `Json.MaxParseDepth` in [`ConfigureEngine`](options.md#jint-engine-options-configureengine), where 0 means 64);
- a value that cannot be written as JSON, such as `NaN`;
- a [reserved name](#reserved-names);
- a [function](functions.md) or [library](libraries.md) whose text is not valid.

**Pass only the data the document needs.** Every expression converts the whole context to JavaScript values, even the parts it does not read. This counts against `ExpressionTimeout`, but not against `MemoryLimitBytes`.

If the context is too large to convert in time, every expression fails.

### Reserved names

JavaScript already uses these names, so they cannot be context names:

- `this`, `true`, `false`, `null`, `undefined`, `NaN`, `Infinity` and `__proto__`;
- `break`, `case`, `catch`, `class`, `const`, `continue`, `debugger`, `default`, `delete`, `do`, `else`, `enum`, `export`, `extends`, `finally`, `for`, `function`, `if`, `import`, `in`, `instanceof`, `new`, `return`, `super`, `switch`, `throw`, `try`, `typeof`, `var`, `void`, `while` and `with`.

If you turn on `Strict` in [`ConfigureEngine`](options.md#jint-engine-options-configureengine), also avoid `implements`, `interface`, `let`, `package`, `private`, `protected`, `public`, `static` and `yield`. Using data, a function or a library with one of those names is then a `SyntaxError`.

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

A failed expression throws a [`JsonExpressionException`](../errors.md). Its inner exception gives the cause:

| Inner exception | Cause |
|---|---|
| `JavaScriptErrorException` | The expression threw an error, its `Promise` was rejected, or it went past `MaxRecursionDepth` (a `RangeError`) |
| `TimeoutException` | The expression took longer than `ExpressionTimeout`, even if it gave a value |
| `StatementsCountOverflowException` | It went past `MaxStatements` |
| `MemoryLimitExceededException` | It went past `MemoryLimitBytes` |
| `InsufficientExecutionStackException` | The expression's source is nested too deeply |
| `InvalidOperationException` | The result is too long, makes the document more than 64 levels deep, or holds an unpaired surrogate or a `BigInt` that is too long. Also thrown for `import()`, because modules are off, and when the result is a function |
| `JsonException` | The result on its own is nested more than 64 levels deep |
| `ArgumentException` | A context value, function, library or name cannot be used in JavaScript. The message names the context entry. The mistake is in your code, not in the expression, except that an expression can make a [library](libraries.md#when-a-library-fails) fail |

`JavaScriptErrorException.ErrorName` is the error's name, such as `TypeError` or any text the author chose, or `null` if the thrown value was not an `Error`. Its message is cut to 1,024 characters.

`StatementsCountOverflowException` and `MemoryLimitExceededException` are Jint's own types. Jint's `JavaScriptException`, `PromiseRejectedException` and `RecursionDepthOverflowException` are never passed on, because they hold the whole thrown value or call stack.
