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

## Translations

The texts are in `Resources/<Area>Texts.resx` (English) and `<Area>Texts.<language>.resx` of each project, and those files
are what counts. To edit the languages side by side, the AppHost has a local [Tolgee](https://tolgee.io):

1. Start the `tolgee` resource in the Aspire dashboard. It keeps running when the AppHost stops, so stop it in the
   dashboard when you're done.
2. Run `tolgee-push` to copy the files into Tolgee. The first push sets everything up.
3. Edit the texts at <http://localhost:8086>. There's no login.
4. Run `tolgee-pull` to write them back to the files, and review them with `git diff`.

The tools also run in a terminal: `dotnet scripts/Tolgee.cs push`, `pull` or `tag`.

- If a push or pull would overwrite texts that were changed on the other side since the last one, it changes nothing and
  lists them. Run the other direction first, or overwrite them with `dotnet scripts/Tolgee.cs push --force` (or `pull`).
- Keys that differ from the last commit are tagged `uncommitted`, those that differ from `origin/main` `not-in-main`.
  Every push and pull updates the tags; run `tolgee-tag` after a commit.
- Tolgee's texts are only a copy: its project can be deleted and pushed again.
- Don't use Tolgee's plurals, which .NET doesn't know. Use a key for each form.

## Pull requests

- Keep a pull request to one change, with tests for it (TUnit for the server, CLI and libraries, bUnit for the admin
  UI).
- The code is formatted with CSharpier, `dotnet format` and Prettier. `dotnet restore` installs a pre-commit hook that
  formats the staged files; CI checks the formatting.
- Add user-facing changes to the Unreleased section of [`CHANGELOG.md`](CHANGELOG.md).
- Schema changes need a migration for each database provider: `./scripts/New-Migration.ps1 -Name <Name>`.

CI builds and tests every pull request. Merged changes are published as the `edge` Docker image; versions are released
by tagging `vX.Y.Z`.
