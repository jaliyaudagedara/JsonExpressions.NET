# Security policy

## Supported versions

Only the latest 0.x release gets security fixes.

## Reporting a vulnerability

Report it privately through [GitHub private vulnerability reporting](https://github.com/JaliyaUdagedara/JsonExpressions.NET/security/advisories/new). Do not open a public issue. Include the package version, and the document, context and options that show the problem.

## Scope

In scope:

- A document, context or expression that, under the default options, reaches .NET, the file system or the host. This includes escaping the Jint engine through a bug in Jint.
- A document, context or expression that ends the host process under the default options, other than by using up its memory.
- A document, context or expression that gets past a documented limit, apart from the known limitations below.

Out of scope, as known limitations (see also [docs/security.md](docs/security.md)):

- `MemoryLimitBytes` is not a hard cap.
- A single built-in call can run past a time limit, because the limits are checked between steps. The fix belongs in Jint.
- Jint is not an operating system security boundary. An escape from its engine is still in scope.
- `ConfigureEngine` can remove the limits or open .NET access.

## Jint

If the cause is a bug in the Jint engine, it also needs fixing upstream in [Jint](https://github.com/sebastienros/jint). Report it here privately first, not as a public Jint issue, so a release can require the fixed Jint version.
