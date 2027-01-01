# Security policy

## Supported versions

Only the latest 0.x release gets security fixes.

## Reporting a vulnerability

Report it privately through [GitHub private vulnerability reporting](https://github.com/JaliyaUdagedara/JsonExpressions.NET/security/advisories/new). Do not open a public issue. Include the package version and the language, and the JSON, variables and options that show the problem.

## Scope

In scope:

- In every language: the value of a variable that runs as code, unless the expression, a function or a library runs it itself.
- In JavaScript: JSON, a variable or an expression that gets past a documented limit, apart from the known limitations below.
- In C#: JSON or the value of a variable that gets past a documented limit, apart from the known limitations below.
- In JavaScript: JSON, a variable or an expression that, under the default options, reaches .NET, the file system or the machine. This includes escaping the Jint engine through a bug in Jint.
- In JavaScript: JSON, a variable or an expression that ends the app's process under the default options, other than by using up its memory.

Out of scope, as known limitations (see also [docs/security.md](docs/security.md)).

JavaScript:

- `MaxMemoryBytes` is not a hard cap.
- A single built-in call can run past a time limit, or never end, because the limits are checked between steps. Reading very long code can run past it too. The fix belongs in Jint.
- Jint is not an operating system security boundary. An escape from its engine is still in scope.
- `ConfigureEngine` can remove the limits or open .NET access, also for functions that a builder adds later.

C#:

- There is no sandbox. An expression, a function or a library can do anything the app can, which includes ending the process.
- Nothing on the builder is a restriction. A library, a reference or a using says what an expression can name, not what it can reach.
- An expression can't be stopped while it is compiled or while it runs, so it can run past `EvaluationTimeout`.
- `MaxResultLength` limits the length of the result, not the memory an expression uses.

## Jint

If the cause is a bug in the Jint engine, it also needs fixing upstream in [Jint](https://github.com/sebastienros/jint). Report it here privately first, not as a public Jint issue, so a release can require the fixed Jint version.
