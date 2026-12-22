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

To run the sample:

```shell
dotnet run --project samples/JsonExpressions.NET.Samples
```

## Public API

When you add a public member:

- add it to that project's `PublicAPI.Unshipped.txt`, or the build fails with RS0016;
- give it XML docs.

## Code style

The build checks most of the style, including explicit types instead of `var`. Check these yourself:

- **A blank line before `if`.** Put a blank line before every `if` statement unless it is the first statement in its block. If a comment sits directly above the `if`, the blank line goes above the comment.
- **JSON test data.** Write it as an indented, multi-line raw string literal.
- **Comments.** Explain a non-obvious why, never what the code shows.

## Branches, commits and pull requests

- Work on a short-lived branch from `main`, and open a pull request to `main`.
- Pull requests are squash merged, so each one becomes a single commit on `main`.
- Commit messages, and so pull request titles, are one-line [Conventional Commits](https://www.conventionalcommits.org/), such as `docs: fix a broken link in syntax.md`.

## Releasing

Set this up once, before the first tag:

- On GitHub, create the `release` environment with a required reviewer, and let only tags that match `v*` deploy to it.
- On GitHub, add a tag ruleset for `v*` that restricts creations, with a bypass only for the people who may release.
- On GitHub, switch on private vulnerability reporting, which [SECURITY.md](SECURITY.md) links to.
- On nuget.org, add a trusted publishing policy for this repository, with the workflow file `release.yml` and the environment `release`. Its scope must allow new packages.
- Add the `NUGET_USER` secret to the `release` environment. It is the nuget.org profile name, not an email address.

A version on nuget.org can never be replaced, so publish a beta first, such as `v0.1.0-beta.1`. Install it in a separate app and check that the README's quick start works. If it needs a fix, publish `beta.2`. Then tag the final version.

For each release, beta or final:

1. Merge the changes to `main`.
2. Tag the release commit on `main`, and push the tag. A tag with a `-` in it is published as a pre-release:

   ```shell
   git tag v0.1.0-beta.1
   git push origin v0.1.0-beta.1
   ```

3. The release workflow checks that the tag is on `main`, then builds, tests and packs. Approve the `release` environment, and it publishes to nuget.org and creates the GitHub release.

Before tagging 0.1.0, remove `--prerelease` and the note about it from the README's install section. The README is part of the package.

After a final release, open a pull request that:

- moves the entries in each `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt`;
- after 0.1.0, sets `PackageValidationBaselineVersion` to `0.1.0` in `Directory.Build.props`, so package validation compares later releases with it.
