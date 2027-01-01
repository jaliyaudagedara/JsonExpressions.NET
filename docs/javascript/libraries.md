# JavaScript libraries

Expressions can use JavaScript libraries. You add the file of a library with `AddLibraries`. This example adds two, Moment and Lodash:

```csharp
string folder = AppContext.BaseDirectory;
JavaScriptLibrary moment = JavaScriptLibrary.FromFile(Path.Combine(folder, "moment.min.js"));
JavaScriptLibrary lodash = JavaScriptLibrary.FromFile(Path.Combine(folder, "lodash.min.js"));
JavaScriptExpressionLanguage language = new JavaScriptExpressionLanguageBuilder()
    .AddLibraries("moment", moment)
    .AddLibraries("lodash", lodash)
    .Build();
JsonExpressionEvaluator evaluator = new(language);
```

Expressions use a library by the name you give it. With the [example data](../example-data.md):

| Expression | Result |
|---|---|
| `${{ moment.utc(order.placedAt).format('DD MMM YYYY') }}` | `"22 Dec 2026"` |
| `${{ lodash.sumBy(order.items, 'quantity') }}` | `3` |

## The file of a library

Download the file, such as `moment.min.js`, from the website of the library. Add it to your project, and copy it to the output folder in the `.csproj` file:

```text
<ItemGroup>
  <None Update="moment.min.js" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

## Which libraries work

The library must be a single UMD or CommonJS file. ES modules, which use `import` and `export`, don't work. A library that needs a browser or Node.js doesn't work either. End a file of your own with what it gives, such as `module.exports = { net, total };`.

The library runs again in every expression that uses it, also through a function. With Moment, that takes about 10 milliseconds each time. For one small calculation, write a [function](functions.md) instead.

## From a URL

`FromText` takes the text of a library, for example from a download:

```csharp
string url = "https://cdn.jsdelivr.net/npm/moment@latest/min/moment.min.js";
string momentText = await httpClient.GetStringAsync(url);
JavaScriptLibrary moment = JavaScriptLibrary.FromText(momentText);
```
