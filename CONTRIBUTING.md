# Contributing

Report security problems privately, as [SECURITY.md](SECURITY.md) describes, never in an issue.

## Prerequisites

The .NET 10 SDK, version 10.0.405 or later ([global.json](global.json) sets this).

## Build, format and test

```shell
dotnet build JsonExpressions.NET.slnx -c Release
dotnet format JsonExpressions.NET.slnx --verify-no-changes
dotnet test -c Release
```

Warnings fail the build.

To test one project:

```shell
dotnet test --project tests/JsonExpressions.NET.Core.Tests -c Release
```

To run the samples:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples.JavaScript
dotnet run --project samples/JsonExpressions.NET.Samples.CSharp
```

## Where things are

Each package has its public types in its root folder. In a language package, the other folders are namespaces of internal types.

`JsonExpressions.NET.Core` finds the markers in a document and writes the results. It has no folders:

- `JsonExpressionEvaluator` is what an app calls. For each call, a `DocumentWalk` goes through the document (the JSON with expressions in it), within its time limit. `DocumentEvaluation` is the walk that runs each expression and builds the result, and `DocumentValidation` the one that only checks them and collects a `JsonExpressionError` for each mistake.
- `IExpressionLanguage` is what a language implements, and `IExpressionLanguageBuilder` is what its builder implements.
- `JsonExpressionServiceCollectionExtensions` has `AddJsonExpressions`, for an app that gets its evaluators from its services (`IServiceCollection`). It adds one language, the `JsonExpressionEvaluator<TLanguage>` of that language, and `JsonExpressionEvaluator`, which works while the app has one language. `IRegisteredLanguage` is how that last one finds the languages. The method of each language package calls it.
- `StringValueParser` splits a string value into text and markers. `ExpressionEnd` asks the language for the end of a marker. `MarkersAsWritten` reads text that is not valid JSON because of the code in its markers, and `JsonRewrite` moves the positions of errors back to the text of the caller. `TypedStrings` gives a string as it is typed, for code that the language can't read after JSON has read its backslashes.

`JsonExpressions.NET.Analyzers` is in the package of `JsonExpressions.NET.Core`, and runs in the compiler of an app. `StringAsNodeAnalyzer` refuses a string that is passed as a node.

`JsonExpressions.NET.JavaScript`:

| Folder | What it holds |
|---|---|
| Root | `JavaScriptExpressionLanguage` runs each expression in a new Jint engine. `JavaScriptExpressionLanguageBuilder` collects functions and libraries, and its `Build()` checks them together, through the language's `With`. `JavaScriptExpressionServiceCollectionExtensions` has `AddJavaScriptExpressions`, which adds the language and its evaluators to the services of an app |
| `Parsing` | `FunctionParser` parses the text of a function, and `LibraryParser` the text of a library. `ExpressionParser` parses an expression that is only validated. `SyntaxErrorFinder` finds the syntax error of a text. `ExpressionEnd` finds the end of a marker, and asks `SyntaxErrorFinder` when a regular expression may end too early |
| `Engines` | `EngineConfiguration` holds the limits and the engine callback, copied from the options, and configures every engine. `CodeCheck` parses new functions and libraries, and runs each once, when the language is built. `ReservedNames` has the names that nothing can have. `EveryStatementDeadline` checks the time before every statement. `PreparedCode` is what a language has parsed. `CodeBinder` gives it to an engine, `LibraryLoader` runs a library when an expression first reads its name, and `LibraryFailures` keeps the exceptions of the libraries that failed |
| `Values` | `VariableBinder` gives the variables to an engine as plain JavaScript values. `NumberSources` keeps the text of numbers such as `10.10`. `ResultSerializer` writes the result as JSON, within the limits |
| `Errors` | `CodeErrors` and `VariableErrors` create the exceptions |

`JsonExpressions.NET.CSharp`:

| Folder | What it holds |
|---|---|
| Root | `CSharpExpressionLanguage`, and `CSharpExpressionLanguageBuilder`, which collects functions, libraries, references and usings. Its `Build()` checks them together, through the language's `With`. `JsonExpressionValue` is what an expression sees of the data. `CSharpExpressionServiceCollectionExtensions` has `AddCSharpExpressions`, which adds the language and its evaluators to the services of an app |
| `Parsing` | `ParsedExpression` parses the text of an expression as the body of a C# method, which is one expression or statements, and the text of a function as one expression. `SyntaxGuard` refuses text that would change or show the generated code. `ExpressionEnd` finds the end of a marker |
| `Compiling` | `CompilationScope` has the usings and the references of a language, with the default ones. `CompilationFactory` creates every compilation. `DependencyResolver` gives C# the assemblies of the app: text can name the types of the default assemblies and the references, and generated code those of all others, through an extern alias. `GeneratedSource` adds the JSON property names in the text as extension properties of `JsonExpressionValue`. `NameFinder` finds the variables, functions, libraries and properties that text uses. `CompileThread` runs Roslyn on a thread with a large stack. `AssemblyLoader` loads each result so that it can be unloaded, so nothing may hold a generated type for longer than the language lives. `CompileError` is a compile message with its position, and `CodeErrors` creates the exceptions for what a builder added |
| `Libraries` | `LibraryTypes` checks the classes of the libraries, and has those of a language. Nothing is compiled: a library is its class as it is |
| `Functions` | `FunctionCompiler` turns the functions that a builder adds into one generated class: text becomes a method, and a delegate a field. A builder that starts from a language adds a class that derives from the one before. `DelegateFunctions` gives each run its delegates, so no generated class keeps them |
| `Expressions` | `CompiledCode` is what the expressions of a language are compiled with: its scope, its libraries and its functions. What a builder adds goes through `CompiledCode.With`. `ExpressionCompiler` turns one expression into a class that derives from the functions class, in an assembly of its own. `ExpressionCache` keeps parsed and compiled expressions, and compiles each one once, also under many threads |
| `Values` | `ResultSerializer` and `ResultWriter` write the result as JSON, within the length limit and the token |

- **`Errors` holds what several namespaces share.** A helper for one type sits beside that type, such as `LibraryFailures` in `Engines`.
- **A namespace never uses one that uses it.** That is why `CodeErrors` of the C# package is in `Compiling`, which has the lowest types there.
- **The culture is not set in `CompileThread`.** Each call that needs the invariant culture passes it, and `CSharpExpressionLanguage` sets it while an expression runs.

Shared by the packages:

- `src/Shared` is source that the packages compile in, not a project. `LanguageMessages` has the words for a mistake that every language reports the same way, and Core uses it too. `BuilderNames` checks the names of the functions and libraries of a builder. `LanguageServices` is what `AddJavaScriptExpressions` and `AddCSharpExpressions` do the same way: it sets the options, keeps what each call adds, and builds one language from all of it.
- `tests/Shared` is compiled into the test projects of both languages. `LanguageFacts`, `LanguageBuilderFacts` and `LanguageServicesFacts` say what every language, its builder and its `Add...Expressions` methods must do in the same way. Each test project derives a class from them, and `LanguageTexts` has the functions and the library of the facts, written in that language.

## Public API

When you add a public member:

- add it to that project's `PublicAPI.Unshipped.txt`, or the build fails with RS0016;
- give it XML docs.

The context has the variables, the options say how expressions run, and the builder adds what expressions can use. So:

- **`JsonExpressions.NET.Core` knows a function only as a name and a text,** in `IExpressionLanguageBuilder`. It knows nothing about libraries.
- **An option is never a function, a library, a reference or a using.** Those are members of a builder.
- **A new member of `IExpressionLanguageBuilder` needs a default body that works,** so that a builder someone else wrote still compiles. A member that one language must refuse stays off the interface.
- **The two language packages use the same words for the same thing:** the names of options, builders and methods, and the messages of exceptions. The tests in `tests/Shared` run for both and pin them. `LanguageBuilderFacts` compares the public members of both builders and both languages by reflection, so a member that only one language has is named in that language's test class. `LanguageServicesFacts` compares the `Add...Expressions` methods in the same way.
- **The classes with the `Add...Expressions` methods are in the namespace `JsonExpressions.NET`,** in every package, so an app needs one `using` for them. `JsonExpressions.NET.CSharp` is not the place: every C# expression imports that namespace.
- **`Add...` throws only for `null`, and after `Build()` has returned the language.** Everything else is checked in `Build()`, with an exception that names the entry.

People store C# expressions, and no build checks those when the package changes. So in `JsonExpressions.NET.CSharp`:

- **Don't give `JsonExpressionValue` what .NET has.** It gets a value into C#: no method of `string` or of LINQ, and no operator that C# gives by itself through the conversions to `decimal`, `string` and `bool`. A member stays only when a test fails without it.
- **Write a new method for `JsonExpressionValue` as an extension method.** A member of `JsonExpressionValue` itself breaks every expression that reads a property with that name.
- **Check every cast and operator when you add one to `JsonExpressionValue`.** A new one can make others ambiguous.
- **Treat a new public type in the namespace `JsonExpressions.NET.CSharp` as a breaking change.** Every expression imports that namespace.
- **Treat a new default using or default assembly as a breaking change too.** It can change what a name in a stored expression means.

## Docs and samples

- **A page for every language shows every language.** An example on a shared page is in JavaScript and in C#, or it uses only what is the same for both.
- **Say whose a name is.** The first time a page uses a type or a method, say whether it is from JsonExpressions.NET, .NET or Jint, or is code of the reader's app.
- **Keep a page short:** what it is for, an example with its result, and the rules a reader needs. Leave out internals and rare cases.
- **Write plain sentences,** and only what is true. Check each statement in the code or by running it.
- **One word for one thing:** "options", never "settings", and "JsonExpressions.NET" for the package. Options say how expressions run. A builder adds what expressions can use.
- **No history.** The docs describe the current version: no "before" and "after", and no migration notes. Release notes list what is new, and have one line for each breaking change.
- **The samples are the same in both languages,** unless a thing exists in one only. They read the shop order of `JsonExpressions.NET.Samples.Shared`.
- **When a page changes, check its sample,** and the row of [samples/README.md](samples/README.md).
- **Links in `README.md` are relative, and their addresses are at the end of the file.** nuget.org can't open relative links, so packing changes them to links to the commit that the package was built from.
- **Every example works.** Run it before you put it on a page, and write the result that it gave.
- **`tests/JsonExpressions.NET.Docs.Tests` checks the pages.** It compiles every `csharp` block, evaluates every example that has its result beside it, runs the programs whose output a page shows, and follows every link. It finds a result in a table column named `Result`, in a sentence written as `` `${{ expression }}` gives `result` ``, and after a `text` block as ``This gives `result`.`` It finds an output in the block after a line that ends with `prints:`.
- **A new page goes into `JsonExpressions.NET.slnx`,** and into the tables of [docs/README.md](docs/README.md).

## Code style

The build checks most of the style, including explicit types instead of `var`. Check these yourself:

- **A blank line before `if`.** Put a blank line before every `if` statement unless it is the first statement in its block. If a comment sits directly above the `if`, the blank line goes above the comment.
- **JSON test data.** Write it as an indented, multi-line raw string literal.
- **Comments.** Explain a non-obvious why, never what the code shows.

## Branches, commits and pull requests

- Work on a short-lived branch from `main`, and open a pull request to `main`.
- Pull requests are squash merged into a single commit on `main`. One with several commits that each stand on their own, such as code and docs, is rebased instead.
- Commit messages and pull request titles are one-line [Conventional Commits](https://www.conventionalcommits.org/), such as `docs: fix a broken link in syntax.md`.

## Releasing

Set this up once, before the first tag:

- On GitHub, create the `release` environment with a required reviewer, and let only tags that match `v*` deploy to it.
- On GitHub, add a tag ruleset for `v*` that restricts creations, with a bypass only for the people who may release.
- On GitHub, switch on private vulnerability reporting, which [SECURITY.md](SECURITY.md) links to.
- On nuget.org, add a trusted publishing policy for this repository, with the workflow file `release.yml` and the environment `release`. Its scope must allow new packages.
- Add the `NUGET_USER` secret to the `release` environment. It is the nuget.org profile name, not an email address.

A version on nuget.org can never be replaced, so publish a beta first, such as `v0.3.0-beta.1`. Install it in a separate app and check that the README's quick start works. If it needs a fix, publish `beta.2`. Then tag the final version.

For each release, beta or final:

1. Merge the changes to `main`.
2. Tag the release commit on `main`, and push the tag. A tag with a `-` in it is published as a pre-release:

   ```shell
   git tag v0.3.0-beta.1
   git push origin v0.3.0-beta.1
   ```

3. The release workflow checks that the tag is on `main`, then builds, tests and packs. Approve the `release` environment, and it publishes to nuget.org and creates the GitHub release.
4. Edit the GitHub release, and put the release notes above the generated list of pull requests: what is new, and one line for each breaking change.

Before the final 0.3.0, remove `--prerelease` from both install commands in `README.md`, and the sentence above them. Search for `--prerelease` to be sure.

After a final release, open a pull request that:

- moves the entries in each `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt`;
- sets `PackageValidationBaselineVersion` in `Directory.Build.props` to the new version, so `dotnet pack` fails if a later change breaks its API;
- deletes `src/JsonExpressions.NET.Core/CompatibilitySuppressions.xml` and `src/JsonExpressions.NET.JavaScript/CompatibilitySuppressions.xml` in the same pull request, because an entry that the new baseline does not need fails the pack;
- after the first release of `JsonExpressions.NET.CSharp` only, deletes the empty `PackageValidationBaselineVersion` from its project file, so that it uses the shared one.
