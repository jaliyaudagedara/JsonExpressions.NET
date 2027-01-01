# C# expressions

`JsonExpressions.NET.CSharp` compiles expressions with [Roslyn](https://github.com/dotnet/roslyn), the C# compiler. You can use C# 14, including LINQ.

**C# expressions can do anything your app can, and can't be stopped while they run.** Use them only if you trust the people who write them: see [Security](../security.md).

```csharp
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.CSharp;

ExpressionContext expressionContext = new ExpressionContext()
    .WithJson("order", """
    {
        "items": [
            {
                "name": "pen",
                "price": 10.10,
                "quantity": 2
            },
            {
                "name": "notebook",
                "price": 4.50,
                "quantity": 1
            }
        ]
    }
    """);
JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage());

JsonNode? result = evaluator.EvaluateJson("""
    {
        "subtotal": "${{ order.items.Sum(item => item.price * item.quantity) }}",
        "names": "${{ order.items.Select(item => item.name) }}"
    }
    """, expressionContext);

Console.WriteLine(result);
```

This prints:

```json
{
  "subtotal": 24.70,
  "names": [
    "pen",
    "notebook"
  ]
}
```

The examples below are common cases, not a full list. They use the [example data](../example-data.md).

## Reading data

Every value is a [`JsonExpressionValue`](json-expression-value.md). Use a dot for a property, `[0]` for an item, and LINQ for an array:

| Expression | Result |
|---|---|
| `${{ order.items[0].name }}` | `"pen"` |
| `${{ order.items.Count() }}` | `2` |
| `${{ order.items.Where(item => item.price > 5).Select(item => item.name) }}` | `["pen"]` |
| `${{ order.items.Any(item => item.name == "pen") }}` | `true` |
| `${{ order.items.Select(item => (string)item.name).Contains("pen") }}` | `true` |
| `${{ customer.name.ToString().ToUpper() }}` | `"JOHN DOE"` |
| `${{ customer["first name"] }}` | `"John"` |

To call a method of `string`, such as `ToUpper`, write `ToString()` first. Without it, the error is often about `MemoryExtensions` or `Span`.

To use the items of an array of texts `order.tags` as a `string`, write `order.tags.To<string[]>()`. `OfType<string>()` finds nothing, because the items are not a `string` yet.

## Null and missing properties

A JSON null and a missing property are both `null`:

| Expression | Result |
|---|---|
| `${{ customer.phone }}` | `null` |
| `${{ customer.phone ?? "none" }}` | `"none"` |
| `${{ customer.phone?.number }}` | `null` |
| `${{ customer.phone.number }}` | Error: `Cannot read 'number': the value before it is null or missing. Use '?.' to get null instead.` |
| `${{ order.discount * 2 }}` | Error: `The value is null or missing. Use '??' to give a default.` |
| `${{ (order.discount ?? 0) * 2 }}` | `0` |
| `${{ (decimal?)order.discount * 2 }}` | `null` |

A misspelt property gives `null`, not an error. If you get an error about null, check the names first, also upper and lower case.

## Numbers

| Expression | Result |
|---|---|
| `${{ order.items[0].price }}` | `10.10` |
| `${{ order.items[0].price * 2 }}` | `20.20` |
| `${{ order.items[0].price * 0.9m }}` | `9.090` |

A number from your data is a C# `decimal` when you calculate with it, so prices stay exact. Write your own numbers with an `m`: `${{ Math.Round(655.925m, 2, MidpointRounding.AwayFromZero) }}` gives `655.93`. Without the `m`, a number is a `double`. C# can't multiply it with a `decimal`, and a rounded price can be a cent off.

Numbers and dates are written with the invariant culture, not the culture of the machine. To use another one, name it: `${{ string.Create(CultureInfo.GetCultureInfo("de-DE"), $"{order.items[0].price}") }}` gives `"10,10"`.

## Several statements

Write the body of a C# method, with `return`. For an example, see [An expression over several lines](../syntax.md#an-expression-over-several-lines).

`dynamic` doesn't work, and `await` works only inside an `async` lambda or local function.

## Converting

| To get | Write | Result |
|---|---|---|
| Text with values in it | `${{ $"{order.items.Count()} items for {customer.name}" }}` | `"2 items for John Doe"` |
| A formatted number | `${{ $"{order.items[0].price:F1}" }}` | `"10.1"` |
| A date | `${{ order.placedAt.To<DateTimeOffset>().AddDays(3).ToString("dd MMM yyyy") }}` | `"25 Dec 2026"` |
| The name of an enum value | `${{ order.placedAt.To<DateTimeOffset>().DayOfWeek.ToString() }}` | `"Tuesday"`. Without `ToString()`, it is a number |
| An object | `${{ new { customer.name, count = order.items.Count() } }}` | `{"name":"John Doe","count":2}` |

[`To<T>()`](json-expression-value.md#tot) also converts to a class of your app.

As in System.Text.Json, a result has the properties of its own class, but a value inside it, such as an item of a list, has only those of the type that it is declared as. To be sure that a property is hidden, put `[JsonIgnore]` on it.

## When you need a cast

The compiler doesn't know what is in your data. It converts a value by itself only to a `string`, a `bool` or a `decimal`. Write a cast in three cases:

- **You need another type.** `Take` needs an `int`. A number in your data can be `2.5`, so C# doesn't make it an `int` unless you ask. A number that is too large or too small for a `decimal` needs a `double`.
- **You use a pattern,** with `is` or `switch`. A pattern looks at the type that is there, and never converts.
- **You mix a value with a text or a number of your own,** in `? :`, `switch` or `new[]`. Without the cast, C# often finds no common type.

| Expression | Result |
|---|---|
| `${{ order.items.Take((int)order.items[1].quantity).Select(item => item.name) }}` | `["pen"]` |
| `${{ (decimal)order.items[0].price is > 5 }}` | `true` |
| `${{ (string)customer.name switch { "John Doe" => 1, _ => 2 } }}` | `1` |
| `${{ order.items.Select(item => item.quantity > 1 ? (decimal)item.price : 0m) }}` | `[10.10,0]` |

If the error says that a call is ambiguous, C# can't choose between several methods with that name. Convert the value to the type you want: for an array of texts `order.tags`, write `string.Join(", ", order.tags.To<string[]>())`.

## Your own code

| To | Use |
|---|---|
| Call a lambda or a method of your app | [`AddFunctions("CalculateLineTotal", OrderHelper.CalculateLineTotal)`](functions.md) |
| Call the static methods of one class | [`AddLibraries("Pricing", typeof(PricingHelper))`](libraries.md) |
| Use all public classes of an assembly, such as a NuGet package | [`AddReferences(typeof(LineItem).Assembly)`](references-and-usings.md) |
| Write their names without the namespace | [`AddUsings("Shop.Models")`](references-and-usings.md) |

## Names

A variable or a property with the name of a C# keyword needs an `@`, such as `@class` or `order.@class`.

A property with a name that C# already uses for every value, such as `ToString` or `Equals`, needs brackets: `order["ToString"]`.

## Speed

- The first use of an expression compiles it, so it is slow. After that it is fast. A language keeps the last 2,000 different expressions.
- Expressions compile one after the other. With hundreds of different ones, the first evaluation can pass the [`EvaluationTimeout`](../evaluating.md#options), so raise it. With more than 2,000 in one JSON, they compile again each time.
- Pass values that change as variables of the [context](../context.md), not in the text: `price * rate` is compiled once, but `price * 0.15m` and `price * 0.2m` are two expressions.
- To give an object, return `new { ... }` itself. An expression that gives it to `JsonSerializer`, `JsonValue.Create` or a generic class of your own uses some memory until your app ends.

## Errors

The [exception](../errors.md) has the cause as its inner exception:

| Inner exception | Cause |
|---|---|
| `InvalidOperationException` | The expression doesn't compile. The message is from the C# compiler, with the line and column in the expression |
| `InvalidOperationException` | A value is null, missing or of another type, or the result is a function without `()` |
| `NullReferenceException`, `ArgumentNullException` | A value or an array is null or missing. Check the names of the properties |
| `ArgumentException` | A variable has the name of a function or a library |
| Any other | The expression threw it, or System.Text.Json can't write the result |
