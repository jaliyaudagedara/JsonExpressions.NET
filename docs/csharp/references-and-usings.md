# C# references and usings

With a reference, expressions can use the public classes of an assembly. With a using, they can leave out the namespace, as in a C# file.

```csharp
namespace Shop.Models;

public sealed record LineItem(string Name, decimal Price, int Quantity);
```

```csharp
CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    .AddReferences(typeof(LineItem).Assembly)
    .AddUsings("Shop.Models")
    .Build();
```

With the [example data](../example-data.md), `${{ order.items.To<List<LineItem>>().Count }}` gives `2`. Without the using, write `Shop.Models.LineItem`.

- A using without its reference is an error in `Build()`, except for [what is there by default](#what-is-there-by-default).
- For a single class with static methods, [a library](libraries.md) is simpler.

## A NuGet package

This example adds [Humanizer](https://github.com/Humanizr/Humanizer):

```shell
dotnet add package Humanizer.Core
```

```csharp
CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
    .AddReferences(typeof(Humanizer.StringHumanizeExtensions).Assembly)
    .AddUsings("Humanizer")
    .Build();
JsonExpressionEvaluator evaluator = new(language);
```

`${{ "item".ToQuantity(order.items.Count()) }}` gives `"2 items"`. For the reference, you can use any public class of the package.

## What is there by default

These usings:

```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using JsonExpressions.NET.CSharp;
```

And these parts of .NET: the base types and collections, LINQ, regular expressions, `System.Numerics`, `System.Text.Json` and `System.Security.Cryptography`.

Your app's own assembly is not there. Add it with `AddReferences`.
