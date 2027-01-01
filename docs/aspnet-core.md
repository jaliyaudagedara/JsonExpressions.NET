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

For C# expressions, call `AddCSharpExpressions()` instead.

If an expression fails, the response has status 500. For the reason, see [Errors](errors.md). ASP.NET Core also logs the exception, which can contain [your data](security.md#your-data-in-exceptions).

## Options

To customize the options of the language, [JavaScript](javascript/options.md) or [C#](csharp/options.md), pass a lambda. In JavaScript:

```csharp
builder.Services.AddJavaScriptExpressions(
    options => options.ExpressionTimeout = TimeSpan.FromSeconds(1));
```

In C#:

```csharp
builder.Services.AddCSharpExpressions(
    options => options.MaxResultLength = 10_000);
```

These are normal .NET options, so `builder.Services.Configure<JavaScriptExpressionLanguageOptions>(...)` works too, also with a section of your configuration.

To customize the [options of the evaluator](evaluating.md#options):

```csharp
builder.Services.Configure<JsonExpressionEvaluatorOptions>(
    options => options.EvaluationTimeout = TimeSpan.FromSeconds(10));
```

## Functions and libraries

`languageBuilder` is the [builder](functions-and-libraries.md) of the language. In JavaScript:

```csharp
builder.Services.AddJavaScriptExpressions((serviceProvider, languageBuilder) => languageBuilder
    .AddFunctions("getInitials", "name => name.split(' ').map(part => part[0]).join('')"));
```

In C#:

```csharp
builder.Services.AddCSharpExpressions((serviceProvider, languageBuilder) => languageBuilder
    .AddFunctions("GetInitials", (string name) => string.Concat(name.Split(' ').Select(part => part[0]))));
```

- Add a library in the same way, with `AddLibraries`.
- To customize the options too, pass both lambdas, the one for the options first.
- If you need a service of your app here, get it from `serviceProvider`. Use only singletons, because the language lives as long as the app. A JavaScript function is text and can't call a service: pass what it needs as a variable.

To [add more to the language](functions-and-libraries.md#adding-more-to-a-language) while your app runs, you need the language itself. Ask for a `JavaScriptExpressionLanguage` or a `CSharpExpressionLanguage`, as you ask for the evaluator. For the options of the new evaluator, ask for an `IOptions<JsonExpressionEvaluatorOptions>` and pass its `Value`.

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

## JSON from a request

If the JSON comes with the request, its author can run code in your app. Never allow that with C#, and read [Security](security.md#if-you-dont-trust-the-authors) first.

If an expression fails, catch the [`JsonExpressionException`](errors.md) and answer with a 400. Do the same for a [`JsonException`](errors.md#text-that-is-not-json), which means that the JSON itself is wrong. Don't send the inner exception of a `JsonExpressionException`, because it can contain [your data](security.md#your-data-in-exceptions).

## At startup

The language is built when your app first asks for the evaluator. To find a broken function when the app starts, ask for the evaluator before `app.Run()`:

```csharp
app.Services.GetRequiredService<JsonExpressionEvaluator>();
```

With both languages, write one line for each, as in `GetRequiredService<JsonExpressionEvaluator<CSharpExpressionLanguage>>()`.

The first request with a C# expression also compiles it, so it is slow. To do that at startup, use this evaluator to evaluate your JSON once with example data. With hundreds of different expressions, see [Speed](csharp/README.md#speed).
