# Customizing a language

After `Build()`, a language can't change. To add more, also while your app runs, start a new builder from the language you have. You can add functions and libraries, and in C# also references and usings. The new language also has everything from the first one.

In ASP.NET Core, [get the language from the services](aspnet-core.md#functions-and-libraries).

This example adds a function.

In JavaScript:

```csharp
JavaScriptExpressionLanguage discountLanguage = new JavaScriptExpressionLanguageBuilder(language)
    .AddFunctions("discount", "total => total >= 20 ? roundMoney(total * 0.1) : 0")
    .Build();
JsonExpressionEvaluator discountEvaluator = new(discountLanguage);
```

In C#:

```csharp
CSharpExpressionLanguage discountLanguage = new CSharpExpressionLanguageBuilder(language)
    .AddFunctions("Discount", "(decimal total) => total >= 20 ? RoundMoney(total * 0.1m) : 0")
    .Build();
JsonExpressionEvaluator discountEvaluator = new(discountLanguage);
```

Here `language` already has the function `roundMoney` or `RoundMoney`, and the new function calls it.

Keep the new language and its evaluator, and reuse them. In C#, a new language compiles its expressions again.
