# Contributing

Report security problems privately, as [SECURITY.md](SECURITY.md) describes, never in an issue.

## Prerequisites

The .NET SDK, version 10.0.405 or later. If you have several, [global.json](global.json) picks .NET 10.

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

With the .NET 10 SDK, this runs the tests on the latest .NET that you have:

```shell
DOTNET_ROLL_FORWARD=LatestMajor dotnet test -c Release
```

To run the samples:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples.JavaScript
dotnet run --project samples/JsonExpressions.NET.Samples.CSharp
```

## Where things are

| Folder | What it holds |
|---|---|
| `src/JsonExpressions.NET.Core` | The evaluator and the context |
| `src/JsonExpressions.NET.JavaScript` | JavaScript expressions, with Jint |
| `src/JsonExpressions.NET.CSharp` | C# expressions, with Roslyn |
| `src/JsonExpressions.NET.Analyzers` | The compiler check in the Core package |
| `src/Shared` | Source that several packages compile in |
| `tests/Shared` | Tests that run for both languages |
| `docs`, `samples` | The docs pages, and an app you can run for each language |

## Public API

When you add a public member:

- add it to that project's `PublicAPI.Unshipped.txt`, or the build fails with RS0016;
- give it XML docs.

If both languages can have it, add it to both, with the same name.

## Docs and samples

- **A page for every language shows every language.** An example on a shared page is in JavaScript and in C#, or it uses only what is the same for both.
- **Say whose a name is.** The first time a page uses a type or a method, say whether it is from JsonExpressions.NET, .NET or Jint, or is code of the reader's app.
- **Keep a page short:** what it is for, an example with its result, and the rules a reader needs. Leave out internals and rare cases.
- **Write plain sentences,** and only what is true. Check each statement in the code or by running it.
- **One word for one thing:** "options", never "settings", and "JsonExpressions.NET" for the package.
- **No history.** The docs describe the current version: no "before" and "after", and no migration notes. Release notes list what is new, and have one line for each breaking change.
- **The samples are the same in both languages,** unless a thing exists in one only. They read the shop order of `JsonExpressions.NET.Samples.Shared`.
- **When a page changes, check its sample,** and the row of [samples/README.md](samples/README.md).
- **Links in `README.md` are relative, and their addresses are at the end of the file.**
- **Every example works.** Run it before you put it on a page, and write the result that it gave.
- **`tests/JsonExpressions.NET.Docs.Tests` checks the pages.** It compiles every `csharp` block, evaluates every example that has its result beside it, runs the programs whose output a page shows, and follows every link inside the repository. It skips the examples that need `moment.min.js` or `lodash.min.js`. It finds a result in a table column named `Result`, in a sentence written as `` `${{ expression }}` gives `result` ``, and after a `text` block as ``This gives `result`.`` It finds an output in the block after a line that ends with `prints:`.
- **A new page goes into the tables of [docs/README.md](docs/README.md).** A new page, project or file in a `Shared` folder also goes into `JsonExpressions.NET.slnx`.

## Code style

The build checks most of the style, including explicit types instead of `var`. Check these yourself:

- **A blank line before `if`.** Put a blank line before every `if` statement unless it is the first statement in its block. If a comment sits directly above the `if`, the blank line goes above the comment.
- **JSON test data.** Write it as an indented, multi-line raw string literal.
- **Comments.** Explain a non-obvious why, never what the code shows.

## Branches, commits and pull requests

- Work on a short-lived branch from `main`, in your fork, and open a pull request to `main`.
- Pull requests are squash merged into a single commit on `main`. One with several commits that each stand on their own, such as code and docs, is rebased instead.
- Commit messages and pull request titles are one-line [Conventional Commits](https://www.conventionalcommits.org/), such as `docs: fix a broken link in syntax.md`.

## Releasing

A version on nuget.org can never be replaced, so publish a beta first, such as `v0.3.0-beta.1`. Install it in a separate app and check that the README's quick start works. If it needs a fix, publish `beta.2`. Then tag the final version.

A patch release, such as 0.3.1, never changes the API of `JsonExpressions.NET.Core`, because a language package also accepts later patches of it.

For each release, beta or final:

1. Merge the changes to `main`.
2. Tag the release commit on `main`, and push the tag. A tag with a `-` in it is published as a pre-release:

   ```shell
   git tag v0.3.0-beta.1
   git push origin v0.3.0-beta.1
   ```

3. The release workflow checks that the tag is on `main`, then builds, tests and packs. Approve the `release` environment, and it publishes to nuget.org and creates the GitHub release.
4. Edit the GitHub release, and put the release notes above the generated list of pull requests: what is new, and one line for each breaking change.

Before the final 0.3.0, remove `--prerelease` from the install commands in `README.md` and `docs`, and the sentence above those in `README.md`. Search for `--prerelease` to be sure.

After a final release, open a pull request that:

- moves the entries in each `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt`;
- sets `PackageValidationBaselineVersion` in `Directory.Build.props` to the new version, so `dotnet pack` fails if a later change breaks its API;
- deletes `src/JsonExpressions.NET.Core/CompatibilitySuppressions.xml` and `src/JsonExpressions.NET.JavaScript/CompatibilitySuppressions.xml` in the same pull request, because an entry that the new baseline does not need fails the pack;
- after the first release of `JsonExpressions.NET.CSharp` only, deletes the empty `PackageValidationBaselineVersion` from its project file, so that it uses the shared one.
