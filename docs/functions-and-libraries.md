# Functions and libraries

Expressions can call functions and libraries that you add to the language with a builder.

| | JavaScript | C# |
|---|---|---|
| A function is | [The text of a JavaScript function](javascript/functions.md) | [A delegate, or the text of a C# lambda](csharp/functions.md) |
| A library is | [A JavaScript file](javascript/libraries.md) | [A class](csharp/libraries.md) |

In C#, expressions can also use [all classes of an assembly](csharp/references-and-usings.md), such as a NuGet package.

## The builder

- Build the language once, when your app starts, and keep it.
- A function, a library and a variable can't have the same name, because an expression uses all three by name.
- If a function or a library is wrong, `Build()` throws an `InvalidOperationException` that [names it](errors.md#a-function-or-library-that-is-wrong).
- After `Build()`, you can't add more to that builder. [Start a new one from the language](#adding-more-to-a-language).

Your code can take either builder as an `IExpressionLanguageBuilder`. It has `AddFunctions` for one or several functions as text, and `Build()`.

## Adding more to a language

To add more to a language, also while your app runs, start a new builder from the language you have. The new language also has everything from the first one.

Here `language` already has the function `roundMoney` or `RoundMoney`, and the new function calls it. In JavaScript:

```csharp
JavaScriptExpressionLanguage discountLanguage = new JavaScriptExpressionLanguageBuilder(language)
    .AddFunctions("calculateDiscount", "total => total >= 20 ? roundMoney(total * 0.1) : 0")
    .Build();
JsonExpressionEvaluator discountEvaluator = new(discountLanguage);
```

In C#:

```csharp
CSharpExpressionLanguage discountLanguage = new CSharpExpressionLanguageBuilder(language)
    .AddFunctions("CalculateDiscount", "(decimal total) => total >= 20 ? RoundMoney(total * 0.1m) : 0")
    .Build();
JsonExpressionEvaluator discountEvaluator = new(discountLanguage);
```

The new evaluator has the default [options](evaluating.md#options). If you use others, pass them too: `new JsonExpressionEvaluator(discountLanguage, options)`.

Keep the new language and its evaluator, and reuse them. In C#, a new language compiles its expressions again.

In ASP.NET Core, [get the language from the services](aspnet-core.md#functions-and-libraries).
