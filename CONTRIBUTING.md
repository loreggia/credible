# Contributing

Thanks for helping with Credible. Bug reports, ideas and pull requests are welcome. For a larger change, open an issue
first so we can agree on the approach before you put work into it. Security problems go through
[private reporting](SECURITY.md), not issues.

## Building and testing

You need the .NET SDK pinned in [`global.json`](global.json) and Node.js (for the TypeScript and SCSS of the server
and the admin UI).

```sh
dotnet restore
dotnet build
dotnet test
```

`dotnet run --project src/Credible.AppHost` runs the server with PostgreSQL and MailPit through .NET Aspire. See
[`AGENTS.md`](AGENTS.md) for the structure of the code and its conventions.

## Pull requests

- Keep a pull request to one change, with tests for it (TUnit for the server, CLI and libraries, bUnit for the admin
  UI).
- The code is formatted with CSharpier, `dotnet format` and Prettier. `dotnet restore` installs a pre-commit hook that
  formats the staged files; CI checks the formatting.
- Add user-facing changes to the Unreleased section of [`CHANGELOG.md`](CHANGELOG.md).
- Schema changes need a migration for each database provider: `./scripts/New-Migration.ps1 -Name <Name>`.

CI builds and tests every pull request. Merged changes are published as the `edge` Docker image; versions are released
by tagging `vX.Y.Z`.
