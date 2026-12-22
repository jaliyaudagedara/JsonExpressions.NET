## What and why

## Checklist

- [ ] The title is a one-line conventional commit, such as `fix: ...`, because it becomes the squash commit.
- [ ] `dotnet build JsonExpressions.NET.slnx -c Release` has no warnings.
- [ ] `dotnet format JsonExpressions.NET.slnx --verify-no-changes` passes.
- [ ] `dotnet test -c Release` passes, and changed behaviour has tests.
- [ ] New public members are in `PublicAPI.Unshipped.txt`, with XML docs.
- [ ] The docs match any changed behaviour.
