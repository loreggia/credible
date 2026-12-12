# AGENTS.md

This file provides guidance to AI coding agents working with code in this repository.

## Overview

Credible is a secret/password manager server for CI/CD pipelines. It has three deliverables: an ASP.NET Core server (REST API + OpenID Connect provider), a Blazor WebAssembly admin UI hosted by the server, and a CLI that pipelines use to fetch secrets. Targets .NET 11 (SDK pinned in `global.json`) with central package management (`Directory.Packages.props`).

## Commands

```sh
dotnet restore
dotnet build                      # also runs `npm ci` once at the root (build/NpmInstall.proj) + `npm run build` for projects with a package.json (see Directory.Build.targets)
dotnet test                       # all test projects (TUnit on Microsoft.Testing.Platform, configured in global.json)

# single test project / filtered tests (TUnit tree-node filter: /assembly/namespace/class/test)
dotnet test --project src/Credible.Server.Tests
dotnet test --project src/Credible.Server.Tests --treenode-filter "/*/*/CreateSecretTest/*"
dotnet test --project src/Credible.Server.Tests --treenode-filter "/*/*/CreateSecretTest/CreateSecret_WithFile"

# run everything locally via .NET Aspire (Postgres + MailPit + server; CLI has explicit start)
dotnet run --project src/Credible.AppHost

# formatting (also run on staged files by the Husky.Net pre-commit hook, installed on restore; checked in CI)
dotnet csharpier format .         # C# (CSharpier, config in .csharpierrc.json)
dotnet format style               # C# (dotnet format, config in .editorconfig)
npm run format                    # TS/SCSS/JSON/MD/YAML (Prettier, root package.json)

# documentation site (docs/, VitePress)
npm run docs:dev                  # local preview with hot reload
npm run docs:build                # type check (tsc) + static site in docs/.vitepress/dist (with the install scripts)

# add an EF Core migration (generates for all three providers: Sqlite, SqlServer, PostgreSql)
./scripts/New-Migration.ps1 -Name <MigrationName>
```

CodeQL runs as an advanced setup (`.github/workflows/codeql.yml`, buildless C#) so that `.github/codeql/codeql-config.yml` can exclude `cs/web/missing-token-validation`: the API only accepts bearer tokens, so CSRF doesn't apply to it. CI (`.github/workflows/ci.yml`) checks the formatting and runs restore → build → test on ubuntu, for pull requests and as the first job of the release workflow (`.github/workflows/release.yml`), which runs on pushes to `main` and on version tags `vX.Y.Z`. After CI it publishes the server zips (the profiles in `Properties/PublishProfiles`), the CLI archives and the Docker images. The CLI (executable `credible`) is native AOT for every platform, so each runtime builds on its own runner (`cli-binaries`): `credible-cli-<rid>.tar.gz` for linux-x64/arm64 and osx-x64/arm64, `credible-cli-win-x64.zip`, each holding only the executable, plus `checksums.txt` (SHA-256 of every archive), which the install scripts `scripts/install/install.sh` (POSIX sh) and `install.ps1` check. The server image `loreggia/credible` is built by the .NET SDK (`-t:PublishContainer`, container settings in `Credible.Server.csproj`; the Dockerfile is for local builds); the CLI image `loreggia/credible-cli` (amd64 and arm64) is built with buildx from the Linux binaries (`build/credible-cli.Dockerfile`). A push to `main` is a prerelease: image tags `X.Y.Z-preview.0.N` and `edge`, archives and checksums as artifacts of the run, and `README-DOCKERHUB.md` / `README-DOCKERHUB-CLI.md` become the Docker Hub overviews. A tag is a release: image tags `X.Y.Z`, `X.Y`, `X` and `latest`, and a GitHub release with the archives, `checksums.txt` and the version's section of `CHANGELOG.md` (`scripts/Get-ReleaseNotes.ps1`). Renaming or adding a CLI asset means updating the install scripts too. A release (not a prerelease) also deploys the documentation site to GitHub Pages (`pages` job, https://credible.lloreggia.ch/), so the site always describes the latest release; CI builds it for every pull request. Versions come from the git tags through MinVer (`Directory.Build.props`), which sets the package and assembly versions of every project.

## Architecture

### Projects (`src/`)

- **Credible.Server** – ASP.NET Core host. Serves the API (`api/v{apiVersion}/[controller]`, so endpoints can use `{version}` themselves), OpenIddict OIDC endpoints (`/connect/*`), Identity Razor Pages (`Areas/Identity`), Scalar API docs at `/docs/` (Development only), and the Blazor WASM UI as static files with `index.html` fallback. Applies EF migrations on startup.
- **Credible.Server.UI** – Blazor WebAssembly admin UI (Fluent UI Blazor v5, light/dark theme following the system unless picked in the header). Use Fluent UI defaults rather than custom styles; the Fluent UI MCP server (`fluent-ui-blazor` in `.mcp.json`, a local dotnet tool) and the skill in `.github/skills/fluentui-blazor-usage` document the v5 API. The Credible brand (teal ramp and fonts) lives in `branding/brand.json`; the build turns it into the Fluent design tokens in `wwwroot/css/brand.css` (`branding/generate-theme.mjs`), which the Identity pages load too. Fonts (Inter, Manrope, JetBrains Mono) are self-hosted from `@fontsource-variable` packages. Has its own `package.json`, an npm workspace of the root `package.json` (single root `package-lock.json`/`node_modules`; TS + SCSS compiled by esbuild/sass during build).
- **Credible.CLI** – System.CommandLine + Spectre.Console tool that calls the API. `AuthenticationService` picks the token source: client credentials (`ClientCredentialsTokenSource`) if a client id or key is configured, else the user's login from `credible login` (`UserTokenSource`, refresh token of the public client `credible-cli`); the access token is cached until shortly before it expires. `Login/`: `login` (browser with PKCE through `LoopbackListener` on `127.0.0.1`, or the device flow), the logins per server in `credentials.json` (`CredentialStore`: DPAPI on Windows, mode 0600 elsewhere) and the profiles in `config.json` (`ProfileProvider`, a configuration source below the manifest), both in `ConfigDirectory` (`CREDIBLE_CONFIG_DIR` in tests). Commands live in `Commands/` (names and aliases in `Globals.Commands`, exit codes in `Globals.ExitCodes`, kept in sync with `docs/cli/exit-codes.md`), each with a `CliCommandAction` registered in `Program.ConfigureServices`. A project's `credible.json` (`Manifest/`: found in the current directory or its parents, or via `--manifest` / `CREDIBLE_MANIFEST`) lists the secrets `run` (child process with them as env vars, `IProcessRunner`), `export` (all at once in a format; escaping in `Commands/Secret/SecretOutput.cs`) and `pull` (files and transforms) need; `run` and `export` read them with one `POST api/v1/Secrets/Values` (`GetSecretValues`). Its server and environment are a configuration source between `appsettings.json` and the environment variables. It is published as native AOT (one publish profile per runtime), so CLI code must stay trim/AOT-safe (JSON uses the source-generated `GeneratedJsonContext` in Shared).
- **Credible.Shared** – request/response DTOs (`Models/<Feature>/`), shared between server, UI, and CLI, plus generic extensions.
- **Credible.Transforms** – pluggable transform pipeline (`ITransformHandler`, `TransformProcessor`; JSON and Text handlers) used to inject secrets into files/text.
- **Credible.AppHost / Credible.ServiceDefaults** – .NET Aspire orchestration and shared telemetry/health defaults. The CLI resource gets its client credentials from the AppHost parameters `cli-client-id` / `cli-client-key` (the client's private key as PEM; AppHost user secrets `Parameters:cli-client-id` / `Parameters:cli-client-key`, or entered in the dashboard); no credentials are committed.
- **docs/** – the documentation site (VitePress 2, still an alpha: pinned to an exact version, so check the built site when bumping it, not just the build), an npm workspace of the root `package.json`, so Prettier covers it. Pages are Markdown under `docs/`: `guide/`, `server/`, `concepts/` and `cli/` (the reference for the server's settings and the CLI's commands; the README only has a quick start and links); the nav and sidebar are in `.vitepress/config.mts`, which also turns the UI's `branding/brand.json` into the theme's brand colours and fonts and copies `scripts/install/install.sh` and `install.ps1` into the output (served at `<site>/install.sh`). Fonts are self-hosted from the same `@fontsource-variable` packages as the UI (`.vitepress/theme`). Its TypeScript (`.vitepress/**/*.ts`, `.mts`, `.vue`) is checked by `tsc` with `docs/tsconfig.json` (extends the root's strict `tsconfig.json`, Node and Vite client types) as part of `docs:build`.
- Tests: `Credible.Server.Tests`, `Credible.Server.UI.Tests`, `Credible.CLI.Tests`, `Credible.Shared.Tests`, `Credible.Transforms.Tests`, with `Credible.Tests.Common` for shared mocks.

### Server feature pattern (vertical slices)

Each feature lives in `Credible.Server/Features/<Area>/`. One static class per operation (e.g. `CreateSecret`) contains a nested `Handler` (implements `IRequestHandler<TReq,TRes>` or `ICommandHandler<TReq>` from `Infrastructure/IRequestHandler.cs`) and a nested FluentValidation `RequestValidator`. Handlers call `_validator.ValidateAndThrowAsync` and `IPermissionService` themselves. Controllers derive from `ApiController` and are thin: they inject the handler with `[FromServices]` and delegate. Handlers are auto-registered by `AddFeatureHandlers` (any class implementing `IRequestHandler`); validators by `AddValidatorsFromAssembly`. Request/response types belong in `Credible.Shared/Models/<Area>/`. Errors are thrown as `ApiException` (e.g. `ApiException.NotFound(...)`) and translated by `UnhandledExceptionMiddleware`. Multipart requests with files use `[FromMultipartJson]` + `IFormFileCollection`.

### Data access

`ApplicationDbContext` is abstract over three provider subclasses in `DataAccess/ProviderContexts` (Sqlite, SqlServer, PostgreSql), chosen by `Credible:Database:Provider`. Each provider has its own migrations folder under `Migrations/`, so schema changes must be added for all three (use `scripts/New-Migration.ps1`). `EntityInterceptor` stamps `Creator`/`Modifier` on `IEntity` from the current principal; `AuditInterceptor` writes audit entries. Sensitive columns (secret `Value`/`Content` and their versions, `Setting.SensitiveValue`, `TokenCertificate.Data`) are encrypted at rest when a KEK is configured (`Encryption/`, `Credible:Encryption`): write them through `ISecretProtector.Protect`/`ProtectText` and read them through `UnprotectAsync`/`UnprotectTextAsync`, storing and passing on the row's `KeyId` (null = plaintext); a file's size is the `Size` column, not the encrypted `Content.Length`. Rows stored before a KEK was configured are encrypted on startup (`ExistingDataEncryptor`).

### Auth

OpenIddict server (client credentials for pipelines, auth code + PKCE for the UI and for `credible login`, the device flow for `credible login --device`, refresh tokens, revocation) with ASP.NET Identity users. The server's own public clients (`Credible.UI`, `credible-cli`) are updated on startup by `RegisterClientStartupService`; `LoopbackRedirectApplicationManager` accepts any port on a registered `127.0.0.1`/`[::1]` redirect (RFC 8252). `AuthorizationController` (Identity area) handles the authorize, consent, token, device verification (`/connect/verify`) and logout endpoints. Clients authenticate with a key pair only (`private_key_jwt`, `Authentication/ClientKeyAuthentication.cs`, which also refuses replayed assertions): their public keys are the OpenIddict application's JSON Web Key Set (`Features/Clients/ClientKeys.cs`), and the CLI signs the client assertion with `Credible.Shared.Authentication.ClientAssertion`; there are no client secrets; optional Azure AD external login. API authorization uses scope-based policies (`ServerGlobals.Policies.ApiScope` / `AdminScope`) plus an `AdminRole` policy. Folder-level permissions (users/groups/clients, `PermissionLevel`) are enforced via `IPermissionService`. Sensitive values in API DTOs (secrets, generated private keys/passwords, transform output) are marked `[Sensitive]` (`Credible.Shared.Transport`): with a transport session (handshake at `api/v1/Transport/Sessions`, ticket in the `Credible-Session` header) the server seals them (`Infrastructure/Transport`), the CLI and UI clients open them in their `TransportHandler`, and in `Required` mode `SensitiveDataFilter` refuses plain calls to actions that carry them; mark new sensitive properties, and non-JSON sensitive actions with `[SensitiveData]`. An admin bootstrap token is logged at startup (`LogAdminTokenStartupService`).

### Configuration

Mails are sent through `IEmailSender` (`Infrastructure/Email`, not the Identity UI interface of the same name) as an `EmailMessage` (heading, paragraphs, details, one button, notes, all plain text); `EmailRenderer` turns it into the HTML part (`Templates/EmailLayout.razor`, rendered with `HtmlRenderer`: inline styles, no images) and the plain text part, and the `IEmailProvider` of the configured provider (`SmtpEmailProvider`, `SendGridEmailProvider`) sends both. The content of each mail is built by a static function (`IdentityEmails`, `SecretExpiryEmail`), which the senders (`IdentityEmailService`, `SecretExpiryNotificationJob`) and the Development-only previews at `/dev/emails` (`EmailPreviews`, sample data, HTML and `?format=text`) share; add a preview for a new mail.

Server settings are under the `Credible` section (`Database`, `Authentication`, `Email` with Smtp/SendGrid providers) plus `ConnectionStrings:Database`/`Smtp`; options are validated on start and invalid config is printed and exits with code 1. Environment variable form: `Credible__Database__Provider`.

### Tests

Server tests are handler-level, not HTTP-level: `DbContextTest` builds a DI container with an in-memory SQLite DB per test; `FeatureTest<THandler>` adds feature handlers and exposes `Handler`, with `UseAdminUser()` / `UseNormalUser()` to switch the current principal (`TestClaimsPrincipalAccessor`). Assertions use TUnit's `await Assert.That(...)`.

UI tests (`Credible.Server.UI.Tests`) are bUnit component tests, mirroring the UI's folders (`Components/`, `Pages/<Area>/`). Each test class derives from `UiTest`, which creates a `BunitContext` per test with the Fluent UI services and JS interop in loose mode (Fluent UI's own JS calls return defaults). Render components with `Render<T>()`, which first renders the Fluent UI providers (`Providers`), so toasts and dialogs show up; `ToastMessages` lists the shown toasts. Tests set up the modules they check with `Context.JSInterop.SetupModule("./js/...")` and verify the calls on the returned module; `ImportCount(path)` checks that a module is imported once and `FailImport(path, message)` makes the import throw a `JSException`. Find icon-only buttons by their accessible name with `FindByLabel(component, "...")` (the `IconButton` component sets it). Dialogs are shown through the Fluent `IDialogService` (its task completes when the dialog closes, so don't await it in tests) and render in `Providers`; API calls go to an `HttpClient` with a fake handler. The TypeScript modules themselves aren't tested (no browser).

## Conventions

- File-scoped namespaces, nullable enabled, implicit usings (`Directory.Build.props`); constants such as scopes, roles and policy names live in `SharedGlobals` / `ServerGlobals`.
- Migrations are treated as generated code — don't hand-edit them.
- Update the documentation (`docs/`) in the same PR as a user-facing change: new or changed commands, options, settings and behaviour.
- Add user-facing changes (features, behaviour, configuration, fixes, security) to the Unreleased section of `CHANGELOG.md` ([Keep a Changelog](https://keepachangelog.com) sections: Added, Changed, Deprecated, Removed, Fixed, Security) in the same PR.
