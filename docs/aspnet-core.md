# ASP.NET Core

Add the package of the language:

```shell
dotnet add package JsonExpressions.NET.JavaScript --prerelease
```

Then register it in `Program.cs`, and ask for a `JsonExpressionEvaluator` where you need it:

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddJavaScriptExpressions();

WebApplication app = builder.Build();
app.MapPost(
    "/orders/preview",
    (JsonObject order, JsonExpressionEvaluator evaluator) =>
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", order);

        return evaluator.EvaluateJson("""
            {
                "firstPrice": "${{ order.items[0].price }}"
            }
            """, expressionContext);
    });
app.Run();
```

For C# expressions, call `AddCSharpExpressions()` instead. The rest of this page works the same, with [functions written in C#](csharp/functions.md).

## Options

To customize the [options of the language](javascript/options.md):

```csharp
using JsonExpressions.NET.JavaScript;

builder.Services.AddJavaScriptExpressions(
    options => options.ExpressionTimeout = TimeSpan.FromSeconds(1));
```

These are normal .NET options, so you can also read them from `appsettings.json`:

```json
{
  "Expressions": {
    "ExpressionTimeout": "00:00:01"
  }
}
```

```csharp
builder.Services.AddJavaScriptExpressions();
builder.Services.Configure<JavaScriptExpressionLanguageOptions>(
    builder.Configuration.GetSection("Expressions"));
```

Write the time as hours, minutes and seconds. .NET reads `"1"` as one day.

To customize the [options of the evaluator](evaluating.md#options):

```csharp
builder.Services.Configure<JsonExpressionEvaluatorOptions>(
    options => options.DocumentTimeout = TimeSpan.FromSeconds(10));
```

## Functions and libraries

`languageBuilder` is the [builder](functions-and-libraries.md) of the language:

```csharp
JavaScriptLibrary moment = JavaScriptLibrary.FromFile(Path.Combine(AppContext.BaseDirectory, "moment.min.js"));
builder.Services.AddJavaScriptExpressions((serviceProvider, languageBuilder) => languageBuilder
    .AddFunctions("initials", "name => name.split(' ').map(part => part[0]).join('')")
    .AddLibraries("moment", moment));
```

If you need a service of your app here, get it from `serviceProvider`. Use only singletons, because the language lives as long as the app. A JavaScript function is text and can't call a service: pass what it needs as a variable.

To set options too, pass both:

```csharp
builder.Services.AddJavaScriptExpressions(
    options => options.ExpressionTimeout = TimeSpan.FromSeconds(1),
    (serviceProvider, languageBuilder) => languageBuilder
        .AddFunctions("initials", "name => name.split(' ').map(part => part[0]).join('')"));
```

To [customize the language](customizing-a-language.md) while your app runs, you need the language itself. Ask for a `JavaScriptExpressionLanguage` or a `CSharpExpressionLanguage`, as you ask for the evaluator.

## Both languages

Register both, and say which evaluator each endpoint uses:

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.JavaScript;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddJavaScriptExpressions();
builder.Services.AddCSharpExpressions();

WebApplication app = builder.Build();
app.MapPost(
    "/javascript",
    (JsonObject order, JsonExpressionEvaluator<JavaScriptExpressionLanguage> evaluator) =>
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", order);

        return evaluator.EvaluateString("${{ order.items.map(item => item.name) }}", expressionContext);
    });
app.MapPost(
    "/csharp",
    (JsonObject order, JsonExpressionEvaluator<CSharpExpressionLanguage> evaluator) =>
    {
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("order", order);

        return evaluator.EvaluateString("${{ order.items.Select(item => item.name) }}", expressionContext);
    });
app.Run();
```

With the `order` of the [example data](example-data.md), both give `["pen","notebook"]`.

With both registered, asking for a plain `JsonExpressionEvaluator` throws an exception, because it doesn't say which language you want.

## Errors

If an expression fails, the response has status 500.

If the document comes with the request, its author can run code in your app. Never allow that with C#, and read [Security](security.md#if-you-dont-trust-the-authors) first. Then [validate](evaluating.md#validating) it, and give a 400 with the mistakes:

```csharp
app.MapPost(
    "/documents/validate",
    (JsonObject document, JsonExpressionEvaluator evaluator) =>
    {
        IReadOnlyList<JsonExpressionError> errors = evaluator.ValidateNode(document, ["order"]);

        return errors.Count == 0 ? Results.Ok() : Results.BadRequest(errors);
    });
```

When you evaluate it, catch the [`JsonExpressionException`](errors.md) too. Its inner exception can contain [your data](security.md#your-data-in-exceptions).

## Finding mistakes at startup

The language is built when your app first asks for the evaluator. To find a broken function when the app starts, ask for the evaluator before `app.Run()`:

```csharp
app.Services.GetRequiredService<JsonExpressionEvaluator>();
```

With both languages, write one line for each, as in `GetRequiredService<JsonExpressionEvaluator<CSharpExpressionLanguage>>()`.

## The first C# request

The first request with a C# expression also compiles it, so it is slow. To do that at startup, [validate](evaluating.md#validating) your documents once.
