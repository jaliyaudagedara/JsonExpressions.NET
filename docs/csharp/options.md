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

There is no limit for time or memory: see [Security](../security.md).

With a builder, pass the options to its constructor: `new CSharpExpressionLanguageBuilder(options)`. For ASP.NET Core, see [Options](../aspnet-core.md#options).

## Good to know

- Numbers and dates are written with the invariant culture, not the culture of the machine.
- Native AOT and trimming are not supported. A single-file app works.
