# Changelog

All notable changes to Credible are listed in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Changes that are merged but not yet part of a version are listed under Unreleased. To release a version, rename
Unreleased to the version and the date (`## [1.2.0] - 2026-12-10`), add an empty Unreleased section above it, and push
the tag `v1.2.0` of that commit: the release workflow publishes the version's section as the notes of its GitHub
release.

## [Unreleased]

## [0.7.0] - 2027-01-02

### Added

- The admin UI, the account pages, the server's messages and the mails are available in German. By default they're in
  the browser's language, with dates and numbers in its region; the language menu in the header, also on the login page,
  chooses another one, which is saved on the account when signed in. The CLI stays in English.
- Mails are in the language chosen on the recipient's account. The new setting `Credible:Localization:DefaultLanguage`,
  also on the Settings page, is the language for recipients who haven't chosen one (English unless changed).

### Changed

- Admin UI: dates and file sizes are shown in the format of the browser's region everywhere, also the date a secret
  expired on, and the messages for missing and too long values and those shown while logging in and out are worded more
  clearly.
- Account pages (login, registration, account management): the messages for missing and invalid values and some titles
  and hints are worded more clearly.
- API and CLI: some messages are worded more clearly: a transform's warning for a skipped secret, the question before an
  environment with values or permissions is deleted, and those with the name of an area, e.g. `User groups` instead of
  `UserGroups`.
- Settings: an invalid value is refused with a message about the setting, without the names of the server's classes.

### Fixed

- Account pages: a failed change, e.g. an external login that couldn't be added or removed, is shown as an error rather
  than as a success.
- Admin UI: a name with a `<` in it (e.g. `a<b`) no longer keeps the dialogs of the item, e.g. the confirmation to delete
  it, or an error message with the name from being shown.

## [0.6.0] - 2026-12-25

### Added

- Admin UI: the secrets list flags a secret whose value for another environment expires soon or has expired with a
  warning icon in its Status column, naming the environment in its tooltip; the folder items of the API carry it as
  `otherExpiry`.
- Admin UI: the Secrets page keeps the selected folder and the open secret or transform in its address, so a reload
  and a copied link show the same place, and the back button goes to the previous folder (closing an open editor).
- Admin UI: the Audit page has filters after the search box, for a date range, the type of change, the user or client
  and the entity. The audit API (`GET api/v1/Audit`) takes them as the query parameters `From`, `To` (excluded),
  `Type`, `User` and `Entity`, and `GET api/v1/Audit/Users` lists the users and clients that have entries.

### Changed

- The audit log no longer records sign-ins as changes: OpenIddict's ad-hoc authorizations and its tokens, created and
  redeemed on every sign-in, token request and refresh, are left out (revoking one is still recorded), as are updates
  that change only a row's concurrency token, such as the clients saved unchanged on startup. Federated logins are
  still recorded as `Login`.
- Admin UI: the Audit page shows the changed entity by name ("User", "Client", "Authorization", …) instead of its
  database table, which is in the tooltip; the search finds entries by these names too. Changes made by the server
  itself (on startup, by background jobs) show "System" as their user instead of "Unknown", and the Date column is
  wide enough for its date.
- Admin UI: the Audit page names what an entry changed next to its entity ("Client · Build pipeline", a secret's value by
  its path and environment, a permission by its folder and whom it's granted to), and an expanded entry lists its values
  as fields with readable names instead of raw JSON: the old and new value of each changed one, what they refer to
  (folders, environments, roles, users, …) by name, dates in the browser's time zone, and hidden values (e.g. a
  password) as "Hidden". Values that say nothing to a reader, such as concurrency tokens, are left out. The row's key can
  still be copied; a created row shows its real key while it exists, where the log recorded a temporary one. In the
  audit API (`GET api/v1/Audit`) an entry's `Key`, `Fields` and `Name` replace `PrimaryKey`, `AffectedColumns`,
  `OldValues` and `NewValues`.
- Environments are ordered with "Move up" and "Move down" in their "More actions" menu instead of a sort order number,
  and a new environment comes last. In the API, `POST api/v1/Environments/{uid}/Move` moves one by an `Offset` of places,
  and `SortOrder` is no longer part of creating, updating and listing environments: the list is in their order.
- Admin UI: administrators are called that throughout: the Users list shows an "Administrator" badge next to the email
  instead of an "Admin" column, and the switch in the user panel says that it gives the built-in Admin role.
- Admin UI: the bar between the folder tree and the secrets list is a thin line, which shows its handle when the mouse is
  over it.
- Admin UI: a changed setting in the home page's recent changes shows which one it is, and links to the settings.
- Admin UI: every list (secrets, environments, clients, users, user groups, roles) shows the same row actions, Edit
  and a "More actions" menu with the others as labelled items (e.g. Download, Revoke, Manage keys, Reset password,
  Delete), instead of a different row of icon buttons per page. On file secrets, Edit and Delete were cut off.
- Admin UI: on the Settings page, Save and Discard stay at the bottom of the window with the number of unsaved changes,
  the Email section shows only the selected provider's settings (the other provider's keep their values), and the
  timeout and the maximum file size are entered as a number with a unit (e.g. 10 seconds, 5 MB) instead of `00:00:10`
  and `5242880`.
- Admin UI: labels, titles and buttons use sentence case and "Email" throughout (e.g. "User groups", "Create
  secret"), and "Log in" / "Log out" as on the login page. Every list page has a one-line description under its title.
- Admin UI: the navigation has a heading for each group (General, Access, Administration) instead of one heading and a
  divider, and the account menu and its popover show the same initials.
- Admin UI: the built-in Admin role shows a "Built-in" badge explaining why it can't be edited or deleted, and the
  secrets list's environment picker has a visible label.
- Admin UI: badges follow one rule: tinted for a status (Revoked, Expired, Expiring, Current, Reset on save),
  outlined for where a value comes from or a neutral attribute (Default, Override, Set by environment, Administrator,
  Built-in). A missing value isn't a badge: a secret without one says "No value" in muted text, and the lists show a
  muted dash for other missing values (a version, a description, a client without federated credentials), where they
  showed a hyphen or nothing.
- Admin UI: every create and edit form (secrets, transforms, folders, clients and their keys and federated
  credentials, users, user groups, roles, environments) opens in a side panel of the same width, with Cancel and the
  primary button at the bottom right; centred dialogs are only for confirmations and notifications. Before, some
  forms opened in a centred dialog and side panels had their buttons at the bottom left. The primary button says
  "Create" when creating and "Save" when editing.
- Admin UI: the transform editor shows the preview below the steps, so it fits the side panel.
- Admin UI: in the Edit secret panel, each environment's override is a card with its value, expiry and buttons, the
  buttons in its header, so the fields line up with the default value's.
- Admin UI: an empty list shows what's missing and how to add it (e.g. "No secrets yet" with a Create secret button)
  instead of an empty table, and the paginator is shown only when there's more than one page. On the Secrets page,
  a hint to pick a folder replaces the disabled toolbar until one is selected, and the selected folder's path is shown
  above its list, with its parent folders as links. On a phone, the folder tree is shown above the list instead of
  beside it, the header's search box becomes a button that opens it over the header, so the page no longer runs past
  the screen's edge (the Audit list scrolls sideways instead of cutting off its columns), and a list's filters keep at
  least their own width when they wrap, with the search box filling the rest of its line. In the folder tree, a
  folder's edit button is shown on hover or selection, like its drag handle.
- Admin UI: the Clients list gives the name the width it needs and the client ID what's left, ending the ID in an
  ellipsis only when it doesn't fit (the whole ID is its tooltip and is still copied); the Users and User Groups lists
  no longer show the ID column.
- Admin UI home page: Recent changes names what was changed (a secret's path, a client's name, ...) with what happened
  ("Updated secret"), and links to it where it still exists, instead of rows like "Update · Folder". A secret and its
  value, or a folder and its creator's permission, saved together are one change, and on a phone who and when go below the name. The data comes from the new
  `GET api/v1/Home/RecentChanges` (Audit read permission).
- Admin UI home page: the count tiles are gone (the navigation links to the same pages). A Needs attention card at the
  top lists the secret values you can read that have expired or expire within `Credible:Secrets:ExpiryWarningDays`,
  the soonest first, each linking to its secret, with the expiry as relative time ("Expired 2 days ago", the date in
  its tooltip) and "Show all" to search for the rest; with none it says that nothing needs attention. Getting started
  comes first while the server has no secret or no client, and is collapsed at the bottom once it has both
  (`GET api/v1/Home/Setup`), with the same heading as the other cards. The expiring values (`GET api/v1/Secrets/Expiring`) now include the secret's kind.
- Admin UI home page: the CLI example is a code block that scrolls sideways instead of wrapping the server's URL, with
  its copy button inside the block.

### Fixed

- The audit log no longer lists a federated credential's claim conditions as changed when only another of its values was,
  and the home page's recent changes no longer load the content of the secrets they name.
- The login page and the other account pages check their forms in the browser again, before sending them: the
  validation script failed with jQuery 4, so the server uses jQuery 3.8, which that script supports.
- The "Remember me" checkbox of the login page looks like the admin UI's checkboxes, in the light and dark theme.
- Admin UI: the email provider is written "SMTP" on the Settings page, the Environments page shows `--environment` as
  code, and the links within the home page's sentences are underlined.
- Admin UI: a row's "More actions" menu still opens after the row changed its place in the list, e.g. after a rename.
- Admin UI: on a phone, lists scroll sideways instead of cutting off short values such as the secrets list's "Default"
  badge and file size, or a client's keys; the Audit list gives the date and type the width they need and the user and
  entity the rest. The descriptions of environments and roles make room for the row's actions.
- Admin UI: on a phone or tablet, where there are no tooltips, the lists wrap long names, emails and descriptions instead
  of cutting them off, and the columns of a client's keys and federated credentials no longer overlap.
- Admin UI: in the light theme, the "Default" badge of the secrets list and the "Configuration file"
  and "Default" badges on the Settings page were white on white.
- Admin UI: the Audit page shows dates in the browser's time zone and date format, with the exact time in UTC as a
  tooltip, instead of the UTC time without its zone.
- Admin UI: the button that clears a value's expiry in the Edit secret panel is in line with the date field instead of
  below it.
- The login and registration pages no longer show the ASP.NET template's text about external authentication services
  when none is configured; their form is centered instead.

### Security

- Admin UI: a hidden secret value shows a fixed number of dots instead of one per character, so its length isn't
  shown until it's revealed. To change a saved value, show it first.

## [0.5.1] - 2026-12-16

The release of 0.5.0, which didn't complete.

### Added

- Keyless pipelines in TeamCity: with JetBrains' OIDC JWT plugin, a TeamCity build authenticates as a client with its
  id token. The admin UI's federated credentials have a TeamCity preset (a build configuration's or project's internal
  ID and a branch), the CLI takes `--federated teamcity` (and detects TeamCity with `auto`) and reads the token from
  `TEAMCITY_BUILD_OIDC_TOKEN`. A TeamCity server's issuer has to be added to
  `Credible:Authentication:FederatedIssuers` (e.g. as `TeamCity`).
- CLI: a project's `credible.json` takes a `scope`, a folder that the paths of its secrets and transforms are relative
  to (`Db` for `MyApp/Db`; `/Shared/Key` stays absolute). The scope applies to the paths on the command line too
  (`--env`, `--secret`, `--transform`) and to the `list` commands, which list the scope's folder with relative paths.
  `--scope` and `CREDIBLE_SCOPE` override it; `--scope /` turns it off.
- CLI: commands that change secrets and folders, e.g. to store a generated credential or rotate a value from a
  pipeline. `secret set` sets a secret's value (with `-e` an environment's override), from `--stdin`, `--value` or a
  `--file`, with `--expires` (a date or `90d`), creating the secret (`--no-create` to only update it) and with
  `--create-folders` its folders; a value that's set replaces a revoked one. `secret delete`, `revoke`, `unrevoke`,
  `rename` and `move`, and `folder create` (`--parents`), `delete` (`--recursive`), `rename` and `move`. Deleting asks
  for confirmation on a terminal and needs `--yes` elsewhere. Conflicts exit with the new code 34.
- API: `PUT api/v1/Secrets/Value` sets one value of a secret by its path, creating the secret (and its folders) if
  asked to, and `POST api/v1/Secrets/{uid}/Move` moves or renames a secret.

### Changed

- Admin UI: folders in the secrets page's tree are moved by dragging the grab handle shown before their edit button
  when the row is hovered, no longer by dragging the name, so the name only selects the folder.
- Admin UI: the secrets page's **Create Secret** button is a split button, with **Upload File** and **Create Transform**
  in its menu.
- Admin UI: the menu's **Security** pages are listed under a section header instead of a collapsible group, each with
  its own icon.
- Admin UI: the audit log and the recent changes on the home page show the email of the user or the name of the client
  that made a change instead of its ID (still in the tooltip, and shown when the user or client no longer exists), and
  the audit log's search finds entries by these names too.
- The folder list (`GET api/v1/Folders`) also returns the parent folders of the folders the caller has a permission on,
  with the permission `None`: their names and places in the tree are visible, their contents aren't. The admin UI
  shows a subfolder under its parent (dimmed, without actions) instead of at the top level, and the CLI's `list`
  commands print full paths instead of `…/Backend`, so a `scope` or `--folder` under a parent the client can't read
  works.
- API: a name that's taken (secrets, folders) and revoking a revoked value (or undoing a revocation that isn't there)
  are refused with 409 Conflict instead of 400 Bad Request.

### Fixed

- Admin UI: the toolbars above the lists wrap when they're narrow, and the secrets list scrolls sideways when the
  folder tree is widened, so no controls or columns are cut off.

### Security

- Moving a folder needs Write on its new parent, or on the Folders area to move it to the top level, as creating it
  there would; Write on the folder itself was enough before, so a folder could be moved under a parent the user
  couldn't change.
- A TeamCity federated credential's subject must have whole internal IDs or `*` between its colons, so that a `*`
  can't match other projects' or personal builds' IDs.

## [0.5.0] - 2026-12-16

Not released completely: Docker Hub refused the build of the CLI image, so only the server image was published, without
a GitHub release, CLI image or documentation update. Its changes are released as 0.5.1.

## [0.4.0] - 2026-12-16

### Added

- Keyless pipelines: a client can have federated credentials (admin UI: **Clients** → **Federated credentials**), so a
  GitHub Actions, GitLab CI, Azure Pipelines or Bitbucket Pipelines job authenticates as the client with its OIDC id
  token instead of a stored key. Each credential names the issuer, the audience and the subject (e.g. a repository's
  branch or environment, also in GitHub's immutable format with the owner's and repository's IDs), with `*` patterns and
  further claim conditions, and shows when it was last used; each use is recorded in the audit log. The CLI takes
  `--federated github|gitlab|azure|bitbucket|auto` (`CREDIBLE_FEDERATED`), `--federated-audience` and
  `--federated-service-connection`.
- Server settings `Credible:Authentication:FederatedIssuers` (the issuers federated credentials may use; GitHub
  Actions, GitLab.com, Azure DevOps and Bitbucket Pipelines by default, more such as a self-managed GitLab can be
  added) and `Credible:Authentication:FederatedTokenMaxLifetime` (24 hours, with 10 minutes' tolerance). New Azure
  Pipelines service connections issue their tokens from the Entra ID tenant: add
  `https://login.microsoftonline.com/{tenant ID}/v2.0` to the allowed issuers. An Azure pipeline names the service
  connection in a task of the stage, or Azure Pipelines issues no token.

### Security

- Federated credentials are limited to the allowed issuers (plain https URLs), need a subject or a claim condition (a
  subject or condition of only `*` is refused, and so is a `*` in a GitHub owner or GitLab group, or in an Azure
  Pipelines subject), and id tokens must be signed by the issuer's current keys, have the credential's audience and
  expire within 24 hours. Unlike key assertions, an id token may be used again until it expires, since GitLab gives a
  job one token.

## [0.3.0] - 2026-12-15

### Added

- `credible update` updates the CLI to the latest release (or to `--version X.Y.Z`), from the same releases (over https
  only) and with the same checksum check as the install scripts, and `credible update --check` tells whether a newer
  one exists (exit code 40). On your own computer the CLI also shows a hint after a command when a newer release is
  available, at most once a day and not in CI, in the Docker image or when stderr is redirected;
  `CREDIBLE_NO_UPDATE_CHECK=1` or `"updateCheck": false` in `config.json` turns it off.
- The documentation describes how a CDN's bot protection, such as Cloudflare's Bot Fight Mode, blocks the CLI in
  pipelines and how to exempt the server from it.
- The server image `loreggia/credible` is also published for `linux/arm64` (each tag is a manifest list of `linux/amd64`
  and `linux/arm64`), and each release has a `credible-server-linux-arm64.zip` package.

### Security

- The server's logs no longer contain email addresses: the mail providers log the subject of a mail without its
  recipient, and the sign-in messages name the user by ID.

## [0.2.4] - 2026-12-14

### Fixed

- The permissions of a folder can be edited again: the published UI couldn't read the list of users, groups and clients
  to choose from ("DeserializeNoConstructor"). The Register button also shows again when registration is enabled.

## [0.2.3] - 2026-12-13

### Added

- The SMTP connection string takes the credentials as `Username` and `Password`, without any encoding:
  `ConnectionStrings__Smtp="Endpoint=smtp://smtp.example.com:587;Username=user;Password=password"`.

### Fixed

- SMTP credentials in the connection string's endpoint (`smtp://user:password@host:port`) with special characters
  didn't work: they weren't decoded, and a password with a `:` was cut off there. They're now percent-decoded, so a user
  name or password with `@`, `:`, `/`, `;` or `%` can be given there encoded.
- An SMTP endpoint without a port uses port 25.

## [0.2.2] - 2026-12-13

### Fixed

- The admin UI and the login pages of the published server (the Docker image and the release zips) still didn't
  load: the server didn't serve the scripts, styles and fonts that the build generates, so the UI stopped with an
  error and the pages had no styles.

## [0.2.1] - 2026-12-13

### Fixed

- The admin UI of the published server (the Docker image and the release zips) didn't load and showed an error: its
  `index.html` still had the build's placeholders instead of the import map and the fingerprinted script.

## [0.2.0] - 2026-12-12

### Added

- A documentation site at [credible.lloreggia.ch](https://credible.lloreggia.ch/), published with each
  release: a getting-started guide, the server's installation, configuration and upgrading, the concepts, the CLI
  reference, which moved there from the README, guides for GitHub Actions, GitLab CI, Azure DevOps, Jenkins, TeamCity,
  Bitbucket Pipelines, Docker and Kubernetes, and for local development with .NET, Node.js, Java, Python and Docker
  Compose. It also serves the CLI's install scripts, at `https://credible.lloreggia.ch/install.sh` and `install.ps1`.
- Install scripts for the CLI (`scripts/install/install.sh` for Linux and macOS, `install.ps1` for Windows) that check
  the download and put the CLI on the `PATH` of GitHub Actions and Azure DevOps pipelines.
- The CLI's Docker image `loreggia/credible-cli` for amd64 and arm64.
- A `checksums.txt` with the SHA-256 of every release archive.
- A CLI build for macOS on Intel (`osx-x64`).
- A project's `credible.json`, found in the current directory or its parents (or via `--manifest`), that lists the
  secrets it needs as environment variables, files and transforms, and can set the server and environment.
- `credible run -- <command>`, which starts a command with the project's secrets as environment variables and exits
  with its exit code.
- `credible export`, which writes all the project's secrets at once as `dotenv`, `shell`, `json`, Java `properties`,
  GitHub Actions, Azure DevOps or TeamCity variables, or into .NET user secrets (`dotnet-user-secrets`).
- `credible pull`, which writes the project's file secrets and runs its transforms.
- The `teamcity` format of `secret get`.
- `POST api/v1/Secrets/Values`, which reads several secret values in one request, with an error for each one that
  can't be read.
- `credible login`, which signs a developer in as themselves, in the browser or with a code on another device
  (`--device`, or when there's no browser), and keeps the login per server; `credible logout` revokes it, and
  `credible whoami` shows the server, the user or client, the environment and the token's expiry.
- CLI profiles (`--profile`, `CREDIBLE_PROFILE`) in the user's `config.json`, each with a server and default
  environment, which rank below the project's `credible.json`.
- The server's `credible-cli` client and the OAuth device flow (`/connect/device`, verification page at
  `/connect/verify`), token revocation (`/connect/revoke`), and `GET api/v1/Connection/Identity`.

### Changed

- The CLI's `dotenv` format (`credible export`, `credible secret get --format dotenv`) writes single-quoted values
  (`NAME='value'`), which Node.js `--env-file`, the `dotenv` npm package and Docker Compose read unchanged, including
  `$`, `"` and `\`. Only values with a single quote or a line break are still double-quoted and escaped.
- The CLI's executable is `credible` (was `Credible.CLI`), native AOT on every platform, without `appsettings.json`.
- The CLI's release archives are `credible-cli-<os>-<arch>.tar.gz` (`.zip` on Windows) and hold only the executable;
  the `-aot` assets are gone.
- The CLI reuses its access token until shortly before it expires, instead of requesting one for every API call.
- The admin UI's home page describes clients with a private key instead of a secret, and links to the documentation.

### Removed

- `secret set-env-var`: use `run` or `export` instead. Without `--user` or `--system` it only set the variable in the
  CLI's own process.

### Fixed

- CLI: a missing or invalid server URL is reported with exit code 2 and how to set it, instead of an unhandled
  exception.
- Restarting the server no longer signs out the admin UI's users: its client is updated instead of deleted and created
  again, which deleted its tokens.
- The consent page of the authorization endpoint could not be shown.
- CLI: messages are no longer broken into lines of the console's width (80 columns in pipelines), which split long
  URLs and paths.
- A new folder's secrets could not be read by path (e.g. `secret get`, `run`) until the folder tree was reloaded.

### Security

- A refreshed token has the user's current roles instead of those of the sign-in, and a refresh token stops working
  when the user's security stamp changes (e.g. a new password).
- The server's own clients (the admin UI's and the CLI's) can't be changed or deleted on the clients page.
- Each sign-in of the admin UI and of `credible login` has an authorization of its own, so a refresh token used twice,
  which revokes the tokens of its authorization, signs out only that sign-in instead of all of the user's ones.
- Only the CLI's client accepts any port on its loopback redirect; the admin UI's redirect URIs must match with their
  port.

## [0.1.0] - 2026-12-04

The first versioned release.

### Added

- Environments (e.g. `development`, `staging`, `production`) with per-environment secret values, and folder
  permissions that can be limited to environments.
- File secrets, and `secret get-file` in the CLI to download them.
- Versions of secret values, revoking values, and expiry dates with notification mails.
- Transforms stored in folders that inject secrets into JSON, XML, key-value and text files, keeping the file's encoding
  and line endings.
- Search across everything the user can see.
- Role-based area permissions, configurable registration, and settings that admins can change at runtime.
- `secret get` and `list` commands in the CLI with output formats for pipelines, and consistent exit codes.
- Generated, stored and rotated token certificates, or configured ones.
- Encryption of sensitive data at rest with a key outside the database.
- Encryption of sensitive values between the clients and the server.
- Mails rendered from a shared HTML and plain text layout.
- CLI builds for Linux arm64 and macOS arm64.
- Version numbers from the git tags (MinVer); Docker images tagged with the version (`1.2.3`, `1.2`, `1`, `latest`),
  and `edge` for the latest build of `main`.

### Changed

- Clients authenticate with a key pair instead of a client secret.
- The admin UI uses Fluent UI Blazor instead of MudBlazor, with the Credible brand and a light and dark theme.
- Folder and secret names are unique within their folder and can't contain path separators.
- Request errors show in dialogs instead of toasts.
- `Credible:Email:FromAddress` is optional.
- Updated to .NET 11.

### Removed

- The CLI's `--keep-variables` option.
- The `prerelease` GitHub release: builds of `main` are artifacts of their workflow run.

### Security

- Secret values are left out of the audit log.
- The password of a new admin user isn't logged.
- The CLI has no committed client credentials, and its `appsettings.json` is optional.

[Unreleased]: https://github.com/loreggia/credible/compare/v0.7.0...HEAD
[0.7.0]: https://github.com/loreggia/credible/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/loreggia/credible/compare/v0.5.1...v0.6.0
[0.5.1]: https://github.com/loreggia/credible/compare/v0.4.0...v0.5.1
[0.5.0]: https://github.com/loreggia/credible/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/loreggia/credible/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/loreggia/credible/compare/v0.2.4...v0.3.0
[0.2.4]: https://github.com/loreggia/credible/compare/v0.2.3...v0.2.4
[0.2.3]: https://github.com/loreggia/credible/compare/v0.2.2...v0.2.3
[0.2.2]: https://github.com/loreggia/credible/compare/v0.2.1...v0.2.2
[0.2.1]: https://github.com/loreggia/credible/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/loreggia/credible/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/loreggia/credible/releases/tag/v0.1.0
