# C# options

```csharp
CSharpExpressionLanguageOptions options = new()
{
    MaxResultLength = 10_000,
};
JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage(options));
```

| Option | Default | What it limits |
|---|---|---|
| `MaxResultLength` | 4,194,304 characters | The length of the result of one expression |

If a result is longer, you get a [`JsonExpressionException`](../errors.md) with an `InvalidOperationException` as its inner exception.

There is no limit for time or memory: see [Security](../security.md).

With a builder, pass the options to its constructor: `new CSharpExpressionLanguageBuilder(options)`. For ASP.NET Core, see [Options](../aspnet-core.md#options).
