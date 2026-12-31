# Documentation

For a first example, see the [quick start](../README.md#quick-start).

| Page | What it is about |
|---|---|
| [Syntax](syntax.md) | Writing `${{ }}` |
| [Context](context.md) | Passing variables to expressions |
| [Evaluating](evaluating.md) | Evaluating and validating a document or a string, time limit, cancellation |
| [Functions and libraries](functions-and-libraries.md) | Adding your own functions and libraries |
| [Customizing a language](customizing-a-language.md) | Adding more to a language you already have |
| [Errors](errors.md) | Finding out why an expression failed |
| [Security](security.md) | Who may write expressions |
| [ASP.NET Core](aspnet-core.md) | Getting the evaluator from the services of your app |
| [Writing a language](languages.md) | Adding another expression language |

| | JavaScript | C# |
|---|---|---|
| Writing expressions | [Expressions](javascript/README.md) | [Expressions](csharp/README.md), [The `JsonExpressionValue` type](csharp/json-expression-value.md) |
| Functions | [Functions](javascript/functions.md) | [Functions](csharp/functions.md) |
| Libraries | [Libraries](javascript/libraries.md) | [Libraries](csharp/libraries.md), [References and usings](csharp/references-and-usings.md) |
| Options | [Options](javascript/options.md) | [Options](csharp/options.md) |

The examples use the [example data](example-data.md).

## Choosing a language

| | JavaScript | C# |
|---|---|---|
| Who may write expressions | Also people you don't trust, with the steps in [Security](security.md#if-you-dont-trust-the-authors) | Only people you trust |
| A running expression | Has limits on time and memory | Can't be stopped |
| `order.items[0].price * 2` | `20.2` | `20.20` |
| The classes of your app | [Not available by default](javascript/options.md#jints-own-options) | [Available after you add them](csharp/README.md#your-own-code) |
| Speed | Starts fast | The first use of an expression is slow, because it is compiled. After that it is fast |
