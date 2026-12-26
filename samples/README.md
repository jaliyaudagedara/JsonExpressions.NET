# Samples

`JsonExpressions.NET.Samples` is a console app with one small file for each feature. It needs the .NET 10 SDK that [global.json](../global.json) asks for. Run it from the repository root:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples
```

This runs every sample. The last one, `external-library`, needs an internet connection.

To run one sample, add its name:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples -- functions
```

| Name | File | What it shows |
|---|---|---|
| `evaluating` | [EvaluatingSample.cs](JsonExpressions.NET.Samples/EvaluatingSample.cs) | The three evaluate methods and cancellation |
| `options` | [JsonExpressionEvaluatorOptionsSample.cs](JsonExpressions.NET.Samples/JsonExpressionEvaluatorOptionsSample.cs) | Limits for the whole call with `JsonExpressionEvaluatorOptions` |
| `syntax` | [SyntaxSample.cs](JsonExpressions.NET.Samples/SyntaxSample.cs) | When a result keeps its type, and an expression over several lines |
| `functions` | [FunctionsSample.cs](JsonExpressions.NET.Samples/FunctionsSample.cs) | Your own functions with `WithFunction` |
| `libraries` | [LibrariesSample.cs](JsonExpressions.NET.Samples/LibrariesSample.cs) | A library file with `WithLibrary` |
| `errors` | [ErrorsSample.cs](JsonExpressions.NET.Samples/ErrorsSample.cs) | Catching `JsonExpressionException` |
| `javascript-options` | [JavaScriptExpressionLanguageOptionsSample.cs](JsonExpressions.NET.Samples/JavaScript/JavaScriptExpressionLanguageOptionsSample.cs) | JavaScript limits, and Jint's options with `ConfigureEngine` |
| `external-library` | [ExternalLibrarySample.cs](JsonExpressions.NET.Samples/ExternalLibrarySample.cs) | Moment, downloaded from a URL, with `WithLibrary` |

The data in [ShopData.cs](JsonExpressions.NET.Samples/ShopData.cs) is the [example data](../docs/syntax.md#example-data) the docs use, so you can try the docs' examples against it.
