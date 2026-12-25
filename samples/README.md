# Samples

`JsonExpressions.NET.Samples` is a console app that shows the main features, one section at a time. Run it from the repository root:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples
```

It needs the .NET 10 SDK that [global.json](../global.json) asks for. Each section of [Program.cs](JsonExpressions.NET.Samples/Program.cs) prints a heading and its result:

1. **EvaluateJson:** an order confirmation evaluated from JSON text.
2. **EvaluateNode:** a webhook payload built in code as a `JsonObject`.
3. **Multi-line expression:** a shipping rule written over several lines, set from C#.
4. **Functions:** an invoice calculated by one expression that defines and calls its own functions.
5. **WithFunction:** three functions added to the context, with no argument, one and several. The first gives the current date. It also shows how to check the functions when your app starts.
6. **Whole values and embedded markers:** how a marker keeps its type, and how a number read unchanged keeps its text. It ends with `EvaluateString` on a single string.
7. **Options:** a shorter `ExpressionTimeout` and a lower `MaxResultLength`, and a result that is too long.
8. **ConfigureEngine:** a price formatted with the default culture, and with German set in the Jint engine options.
9. **C# function:** a function that formats a SKU, written in C# and called from an expression.
10. **Errors:** catching `JsonExpressionException` and reading its path, expression and inner exception.
11. **Cancellation:** a cancelled token stops the evaluation.

The data in [ShopData.cs](JsonExpressions.NET.Samples/ShopData.cs) is the [example data](../docs/syntax.md#example-data) the docs use, so the docs' examples can be tried against it.
