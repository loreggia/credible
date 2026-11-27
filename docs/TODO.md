# Credible – Open Tasks Inventory (2026-11-25)

Inventory of unfinished work, gaps and bugs found by reviewing the code (no open GitHub issues/PRs at time of writing).

## 1. CLI (`src/Credible.CLI`) – least finished part

Today: `secret set-env-var`, `transform`, `test-connection`, plus global `--server/--client-id/--client-secret/--verbose`.

- **`set-env-var` is not useful in pipelines by default**: Process target dies with the CLI process; User/Machine only work on Windows. Need CI-native output: `secret get` to stdout (masked/raw), GitHub Actions (`$GITHUB_ENV`, `::add-mask::`), Azure DevOps (`##vso[task.setvariable;issecret=true]`), `.env` / shell `export` formats.
- **No secret file download**: server has `GET Secrets/File/{uid}` with one-time-token auth, CLI has no command or API client method for it.
- **`transform --keep-variables` is dead**: declared as `Option<string>` (should be bool), never read; and alias `-v` collides with global `--verbose -v`.
- **Alias collision `-s`**: `secret --secret -s` vs global recursive `--server -s`.
- **Error handling/exit codes**: `set-env-var` maps everything (incl. not-found, auth failure, `CliException`) to `UnknownError`; `transform` doesn't catch `CliException`; no `SecretNotFound` exit code.
- **Hard-coded client id/secret in `appsettings.json`** (checked in) – replace with empty defaults; `appsettings.json` is required (`AddJsonFile` not optional) so a missing file crashes the CLI.
- No list/browse commands (folders, secrets, transforms); no osx-arm64 / linux-arm64 publish profiles.
- **Zero tests**: `Credible.CLI.Tests/UnitTest1.cs` is an empty placeholder.
- **`transform` loses the file's encoding and line endings**: the output is always written as UTF-8 with BOM, and line endings are whatever the handlers produce (the JSON handler always writes LF). Keep the input's encoding and line endings; default to UTF-8 without BOM.

## 2. Transforms

- **Secret substitution not implemented**: Text/JSON handlers only do literal/regex replacements with static values; nothing resolves secret references (`--keep-variables` implies this was planned).
- **No authorization on transforms**: no `IPermissionService` checks in any Transforms handler – any API client can list/create/update/delete/execute any transform. Needs a permission model (e.g. folder-scoped or admin-only for edits).
- Regex in `TextTransformHandler` has no timeout (ReDoS risk with user-supplied patterns).
- `TODO dynamic registrations` in `Transforms/Extensions/ServiceCollectionExtensions.cs:22` – handlers hard-registered, `TransformOptions.Definitions` not used to register.
- Only two handler types (JSON, Text); candidates: YAML, XML, env/.properties.
- **Step order isn't saved**: the editor reorders steps by drag and drop, but the UI sends them in list order and `TransformStepEntity` has no order column, so the server reads them back unordered.

## 3. Server tests coverage gaps (`Credible.Server.Tests`)

Missing handler tests for: all **Transforms** features, **Audit** list, Secrets `GetSecretFile`, `GetSecretValue`, `SecretList`, `UpdateSecret`, Permissions `ObjectList`, `OneTimeTokenService`/cleanup job, auth flows. Transforms.Tests has no tests for `TransformProcessor`/`TransformFactory`.

## 4. UI (`Credible.Server.UI`)

- Home page is a bare link list (no Audit link even for admins; no dashboard/getting-started info such as CLI usage).
- Worth a pass: transform editor/preview UX, secret file handling, empty states.

## 5. Docs & repo hygiene

- README "Usage → Configuration" is literally `TODO`: server config (`Credible:*`, providers, email, Azure AD), admin bootstrap token, CLI usage/exit codes, pipeline examples.
- README badges point to `pre-release.yml` / `tagged-release.yml`, but workflows are `docker-release.yml` / `github-release.yml` → broken badges.
- Server `wwwroot/lib` (jQuery/Bootstrap/qr) vendored for Identity pages – consider libman/npm (TODOs there are upstream, ignore).

## 6. Server

- **Development certificates**: OpenIddict signs and encrypts tokens with `AddDevelopmentSigningCertificate()` / `AddDevelopmentEncryptionCertificate()`; recreating a container (or running several instances) invalidates all issued tokens. Needs configurable real certificates.
- **Admin password in the log**: signing in with the admin token creates a missing user with a random password and logs that password at Information level.
- **Users created in the admin UI can't sign in**: `CreateUser` leaves the email unconfirmed while sign-in requires a confirmed account, password reset skips unconfirmed accounts, and the generated password is never shown (`PasswordDialog` and the `ResetPassword` endpoint have no UI).

## Suggested priority

1. CLI pipeline output + secret file download + option fixes (core product promise)
2. Transform authorization + secret substitution
3. Remove checked-in client secret, fix README/docs
4. Tests (CLI, Transforms, missing server handlers)
5. UI polish, extra transform handlers, arm64 builds

## Tracking issues

- #280 CLI: pipeline-friendly secret output
- #281 CLI: download secret files
- #282 CLI: fix --keep-variables and colliding -v / -s aliases
- #283 CLI: consistent error handling and exit codes
- #284 CLI: remove committed client credentials from appsettings.json
- #285 CLI: add tests
- #286 CLI: list commands and arm64 publish profiles
- #287 Transforms: inject secrets into transformed files
- #288 Transforms: no authorization checks on transform endpoints
- #289 Transforms: add regex timeout to TextTransformHandler
- #290 Transforms: register handlers from definitions + new handler types
- #291 Tests: cover transforms, audit, secret reads, one-time tokens
- #292 Docs: configuration/usage docs and README badges
- #293 UI: improve home page
- #318 CLI: keep the input file's encoding and line endings in transform
- #323 Transforms: the order of steps isn't saved
- #325 Server: use real signing and encryption certificates instead of OpenIddict's development certificates
- #326 Server: the generated password of a new admin user is written to the log
- #328 Users created in the admin UI can't sign in or reset their password
- #333 Server: generate and store persistent token certificates when none are configured
- #337 Server: secret values and file contents are written to the audit log in plain text
