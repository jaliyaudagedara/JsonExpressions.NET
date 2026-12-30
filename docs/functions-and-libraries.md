# Functions and libraries

Expressions can call functions and libraries that you add to the language with a builder.

| | JavaScript | C# |
|---|---|---|
| A function is | [The text of a JavaScript function](javascript/functions.md) | [A delegate, or the text of a C# lambda](csharp/functions.md) |
| A library is | [A JavaScript file](javascript/libraries.md) | [A class](csharp/libraries.md) |

## The builder

- Build the language once, when your app starts, and keep it.
- A function, a library and a variable can't have the same name, because an expression uses all three by name.
- If a function or a library is wrong, `Build()` throws an `InvalidOperationException` that [names it](errors.md#when-you-build-a-language).
- After `Build()`, you can't add more to that builder. [Start a new one from the language](customizing-a-language.md).

Your code can take either builder as an `IExpressionLanguageBuilder`. It has `AddFunctions` for one or several functions as text, and `Build()`.
