# Samples

There is one console app for each language package, with one small file for each feature. They need the .NET 10 SDK that [global.json](../global.json) asks for. Run them from the repository root:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples.JavaScript
dotnet run --project samples/JsonExpressions.NET.Samples.CSharp
```

This runs every sample. To run one, add its name:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples.CSharp -- functions
```

## The samples

Both apps have the same samples, in the same order. Only JavaScript has the last one:

| Name | What it shows | JavaScript | C# |
|---|---|---|---|
| `evaluating` | The three evaluate methods and cancellation | [EvaluatingSample.cs](JsonExpressions.NET.Samples.JavaScript/EvaluatingSample.cs) | [EvaluatingSample.cs](JsonExpressions.NET.Samples.CSharp/EvaluatingSample.cs) |
| `validating` | Finding mistakes without running the expressions. In C# also a name that doesn't exist | [ValidatingSample.cs](JsonExpressions.NET.Samples.JavaScript/ValidatingSample.cs) | [ValidatingSample.cs](JsonExpressions.NET.Samples.CSharp/ValidatingSample.cs) |
| `evaluator-options` | A limit for one evaluation with `JsonExpressionEvaluatorOptions` | [JsonExpressionEvaluatorOptionsSample.cs](JsonExpressions.NET.Samples.JavaScript/JsonExpressionEvaluatorOptionsSample.cs) | [JsonExpressionEvaluatorOptionsSample.cs](JsonExpressions.NET.Samples.CSharp/JsonExpressionEvaluatorOptionsSample.cs) |
| `context` | A method for each kind of value, and one context for many documents | [ContextSample.cs](JsonExpressions.NET.Samples.JavaScript/ContextSample.cs) | [ContextSample.cs](JsonExpressions.NET.Samples.CSharp/ContextSample.cs) |
| `syntax` | When a result keeps its type, several statements with a comment, reading variables, and `ContainsExpression` | [SyntaxSample.cs](JsonExpressions.NET.Samples.JavaScript/SyntaxSample.cs) | [SyntaxSample.cs](JsonExpressions.NET.Samples.CSharp/SyntaxSample.cs) |
| `functions` | Your own functions. In C#: a lambda, a method of the app and text | [FunctionsSample.cs](JsonExpressions.NET.Samples.JavaScript/FunctionsSample.cs) | [FunctionsSample.cs](JsonExpressions.NET.Samples.CSharp/FunctionsSample.cs) |
| `libraries` | A library file. In C#: a class of the app and a NuGet package | [LibrariesSample.cs](JsonExpressions.NET.Samples.JavaScript/LibrariesSample.cs) | [LibrariesSample.cs](JsonExpressions.NET.Samples.CSharp/LibrariesSample.cs) |
| `language-options` | The limit for the result of each expression. In JavaScript also Jint's options with `ConfigureEngine` | [JavaScriptExpressionLanguageOptionsSample.cs](JsonExpressions.NET.Samples.JavaScript/JavaScriptExpressionLanguageOptionsSample.cs) | [CSharpExpressionLanguageOptionsSample.cs](JsonExpressions.NET.Samples.CSharp/CSharpExpressionLanguageOptionsSample.cs) |
| `language-builder` | Options, functions and a library in one `Build()`, a function that is added while the app runs, and several functions at once. In C# also a reference and usings | [JavaScriptExpressionLanguageBuilderSample.cs](JsonExpressions.NET.Samples.JavaScript/JavaScriptExpressionLanguageBuilderSample.cs) | [CSharpExpressionLanguageBuilderSample.cs](JsonExpressions.NET.Samples.CSharp/CSharpExpressionLanguageBuilderSample.cs) |
| `services` | The evaluator from the services of an app, with options and a function | [ServicesSample.cs](JsonExpressions.NET.Samples.JavaScript/ServicesSample.cs) | [ServicesSample.cs](JsonExpressions.NET.Samples.CSharp/ServicesSample.cs) |
| `errors` | A failed expression, and what a broken function throws. In C# also a missing cast with its fix | [ErrorsSample.cs](JsonExpressions.NET.Samples.JavaScript/ErrorsSample.cs) | [ErrorsSample.cs](JsonExpressions.NET.Samples.CSharp/ErrorsSample.cs) |
| `library-from-url` | Moment, downloaded from a URL. It needs an internet connection | [LibraryFromUrlSample.cs](JsonExpressions.NET.Samples.JavaScript/LibraryFromUrlSample.cs) |  |

All samples use the shop order in [ShopData.cs](JsonExpressions.NET.Samples.Shared/ShopData.cs), which is the [example data](../docs/example-data.md) of the docs.
