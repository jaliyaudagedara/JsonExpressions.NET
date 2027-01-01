# Security

Expressions are code. Know who writes them:

| | JavaScript | C# |
|---|---|---|
| An expression can use | The variables, functions and libraries you give it | Everything your app can: files, network, environment variables |
| Limits | [Time, memory, statements and more](javascript/options.md) | [The length of the result](csharp/options.md) |
| Can be stopped while it runs | Yes, but one call to a built-in function can run past the time and memory limits, or never end. Reading very long code can run past the time limit too | No |

## If you don't trust the authors

**Never use C#.** Use JavaScript, and:

- Evaluate in a separate process or container with a memory limit, because an expression can end the process it runs in.
- Stop that process from outside if it takes too long.
- [Limit the size of the JSON and the number of evaluations](evaluating.md#options).
- Keep the default limits, or set lower ones.
- Pass only the variables that the author may see.
- Don't open .NET, files or modules with [`ConfigureEngine`](javascript/options.md#jints-own-options).

To report a security problem, see [SECURITY.md](../SECURITY.md).

## Functions and libraries are code too

- The text of a C# function runs as part of your app, like a C# expression.
- A JavaScript library can read every variable.

## Text from users

A user can type an expression, and it runs if you put the text into the JSON or into a function. Use a variable instead:

```csharp
string giftMessage = "Happy birthday, Jane!"; // typed by a user

ExpressionContext expressionContext = new ExpressionContext()
    .WithString("giftMessage", giftMessage);

JsonNode? result = evaluator.EvaluateJson("""
    {
        "message": "${{ giftMessage }}"
    }
    """, expressionContext);
```

- Don't evaluate a result again. A `${{ }}` that the user typed would then run.
- Limit the length of the text, because some built-in functions are slow with long text.

## Your data in exceptions

An inner exception can contain values of your variables: in its message, in its other properties, and in `exception.ToString()`. The `Message`, `Path`, `Expression` and `Language` of a [`JsonExpressionException`](errors.md) never do. If your data is private, log or show only those.
