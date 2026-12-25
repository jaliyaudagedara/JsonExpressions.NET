# Documentation

Start with the [quick start](../README.md#quick-start). These pages have the details.

## Features

These work the same way for every language:

| To | Use | Page |
|---|---|---|
| Give expressions data | `WithData` | [Context](context.md#data) |
| Add your own functions | `WithFunction` | [Context](context.md#functions) |
| Add a library, such as Moment or Lodash | `WithLibrary` | [Context](context.md#libraries) |
| Evaluate a document or one string | `EvaluateJson`, `EvaluateNode`, `EvaluateString` | [Evaluating](evaluating.md#the-three-methods) |
| Limit the time and the output size | `JsonExpressionEvaluatorOptions` | [Evaluating](evaluating.md#options) |
| Stop an evaluation | A `CancellationToken` | [Evaluating](evaluating.md#cancellation) |
| Use one evaluator from several threads | `JsonExpressionEvaluator` | [Evaluating](evaluating.md#using-one-evaluator-from-several-threads) |
| Find out what went wrong | `JsonExpressionException` | [Errors](errors.md) |
| Check a text for markers | `JsonExpressionSyntax.ContainsExpression` | [Security](security.md#template-injection) |
| Add another expression language | `IExpressionLanguage` | [Writing a language](languages.md) |

## Writing expressions

- [Syntax](syntax.md): how to write `${{ }}`, and what it gives.
- [JavaScript](javascript/README.md): what is specific to JavaScript, with its [functions](javascript/functions.md), [libraries](javascript/libraries.md) and [options](javascript/options.md).

## Before you accept expressions from other people

Read [Security](security.md).
