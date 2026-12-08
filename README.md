# Credible

[![Release](https://github.com/loreggia/credible/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/loreggia/credible/actions/workflows/release.yml)
[![GitHub release](https://img.shields.io/github/v/release/loreggia/credible)](https://github.com/loreggia/credible/releases/latest)

Credible is a secret/password manager server aimed for usage in CI/CD pipelines through its CLI access tool.

- The **server** stores secrets (values and files) in folders, with permissions per user, user group and client.
  It hosts the admin UI and the API, and is its own OpenID Connect provider.
- The **CLI** authenticates as a client and fetches secrets in a pipeline, or injects them into files.

> [!WARNING]
> Credible is in early development and not ready for production use yet. Don't use it for secrets that matter: it
> hasn't had a security review, and until version 1.0 a new version can change the API, the CLI, the configuration
> and the database without a migration path.

# Installation

## Server

### Docker

The image is [`loreggia/credible`](https://hub.docker.com/r/loreggia/credible). Its tags are the versions (`1.2.3`,
and `1.2`, `1` and `latest` for the newest of each), and `edge` for the latest build of `main`; see the
[changelog](CHANGELOG.md) for the changes of each version.
[`docker/docker-compose.yml`](docker/docker-compose.yml) is an example running the server with a PostgreSQL database
behind a reverse proxy.

### Self-hosted

Download the server package from the [Releases](https://github.com/loreggia/credible/releases) page, configure it
(see [Server configuration](#server-configuration)) and run `./Credible.Server` from its folder: `appsettings.json`
is read from the current directory.

The database schema is created and migrated on startup.

## Server configuration

The settings are read from `appsettings.json` and from environment variables, where `:` becomes `__`, e.g.
`Credible:Database:Provider` is `Credible__Database__Provider`. They are checked on startup; if one is missing or
invalid, the server prints `Invalid configuration: ...` and exits with code 1.

| Setting                                                    | Default                                | Description                                                                                        |
| ---------------------------------------------------------- | -------------------------------------- | -------------------------------------------------------------------------------------------------- |
| `Credible:Database:Provider`                               | `Sqlite`                               | `Sqlite`, `SqlServer` or `PostgreSql`                                                              |
| `ConnectionStrings:Database`                               | `Data Source=credible.db`              | The connection string for the provider                                                             |
| `Credible:Authentication:Authority`                        | **required**                           | The public URL of the server, e.g. `https://credible.example.com`                                  |
| `Credible:Authentication:UiRedirectUrls`                   |                                        | Additional redirect URLs for the admin UI's OAuth client, e.g. for an API tool                     |
| `Credible:Authentication:SigningCertificate:Path`          |                                        | A PFX file for signing the issued tokens, see [Token certificates](#token-certificates)            |
| `Credible:Authentication:SigningCertificate:Password`      |                                        | The password of the PFX file                                                                       |
| `Credible:Authentication:SigningCertificate:Thumbprint`    |                                        | Instead of `Path`: the thumbprint of a certificate in the personal ("My") certificate store        |
| `Credible:Authentication:SigningCertificate:StoreLocation` | `CurrentUser`                          | The store for `Thumbprint`: `CurrentUser` or `LocalMachine`                                        |
| `Credible:Authentication:EncryptionCertificate:...`        |                                        | The same for the certificate that encrypts the issued tokens                                       |
| `Credible:Encryption:Key`                                  |                                        | A key that encrypts the sensitive data in the database, see [Encryption](#encryption)              |
| `Credible:Encryption:Certificate:...`                      |                                        | Instead of `Key`: a certificate with an RSA key, set like `SigningCertificate`                     |
| `Credible:Encryption:PreviousKey`                          |                                        | The key used before, while rotating the KEK, see [Encryption](#encryption)                         |
| `Credible:Encryption:PreviousCertificate:...`              |                                        | Instead of `PreviousKey`: the certificate used before                                              |
| `Credible:Authentication:AllowRegistration`                | `false`                                | Let visitors create a local account on the registration page                                       |
| `Credible:Authentication:AzureAd:IsEnabled`                | `false`                                | Allow signing in with Microsoft Entra ID (Azure AD)                                                |
| `Credible:Authentication:AzureAd:TenantId`                 |                                        | The directory (tenant) ID                                                                          |
| `Credible:Authentication:AzureAd:ApplicationId`            |                                        | The application (client) ID of the app registration                                                |
| `Credible:Authentication:AzureAd:Instance`                 | `https://login.microsoftonline.com/`   | The sign-in authority                                                                              |
| `Credible:Authentication:AzureAd:AllowRegistration`        | `true`                                 | Create an account for an Azure AD login without a matching one                                     |
| `Credible:Email:Provider`                                  | `Smtp`                                 | `Smtp` or `SendGrid`, for the account emails (e.g. password reset)                                 |
| `Credible:Email:FromAddress`                               | `credible@<authority host>`            | The sender address                                                                                 |
| `Credible:Email:FromName`                                  |                                        | The sender name                                                                                    |
| `ConnectionStrings:Smtp`                                   |                                        | `Endpoint=smtp://<user>:<password>@<host>:<port>`; user and password are optional                  |
| `Credible:Email:Smtp:EnableSsl`                            | `true`                                 | Use TLS for SMTP                                                                                   |
| `Credible:Email:Timeout`                                   | `00:00:10`                             | How long sending a mail may take before it's cancelled                                             |
| `Credible:Email:SendGrid:ApiKey`                           |                                        | The SendGrid API key                                                                               |
| `Credible:Http:EnableHttpsRedirection`                     | `true`                                 | Redirect HTTP requests to HTTPS                                                                    |
| `Credible:Http:EnableHsts`                                 | `true`                                 | Send HSTS headers (not in the Development environment)                                             |
| `Credible:TransportEncryption:Mode`                        | `Required` (`Optional` in Development) | Whether sensitive values may travel unencrypted, see [Transport encryption](#transport-encryption) |
| `Credible:Secrets:MaxFileSize`                             | `5242880`                              | The largest file a file secret can hold, per environment, in bytes                                 |
| `Credible:Secrets:MaxVersions`                             | `20`                                   | Versions kept of each secret's default value and of each override (0 keeps all)                    |
| `Credible:Secrets:ExpiryWarningDays`                       | `14`                                   | Days before a value expires that it shows as expiring and a mail is sent                           |
| `Credible:Secrets:BlockExpired`                            | `false`                                | Refuse expired values like revoked ones (`410 Gone`) instead of serving them with a warning        |
| `Credible:Secrets:ExpiryNotificationRecipients`            |                                        | Where expiry mails go; if empty, to the users with Write on the secret's folder                    |

For example, with PostgreSQL:

```sh
Credible__Database__Provider=PostgreSql
ConnectionStrings__Database="Host=db;Database=credible;Username=credible;Password=..."
Credible__Authentication__Authority=https://credible.example.com
ConnectionStrings__Smtp="Endpoint=smtp://user:password@smtp.example.com:587"
```

For Azure AD, add `<Authority>/signin-oidc` as a web redirect URI of the app registration.

Behind a reverse proxy that terminates TLS, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` so that the server uses
the proxy's `X-Forwarded-Proto` and `X-Forwarded-For` headers (by default they're only accepted from localhost), and
`Credible__Http__EnableHttpsRedirection=false` if the proxy already redirects to HTTPS.

### Runtime settings

Administrators can change some settings without a restart on the admin UI's **Settings** page: registration, the email
settings (except `ConnectionStrings:Smtp`) and the `Credible:Secrets` settings above, except the expiry notification
recipients. The changes are stored in the database and take effect right away; other instances pick them up within a
minute. They're validated like the configuration on startup, so an invalid value is refused instead of saved.

A value from the database wins over `appsettings.json`, but environment variables and command-line arguments win over
the database: a setting set that way is shown as locked. `Credible:Database:*` and `ConnectionStrings:*` are never read
from the database. The SendGrid API key is never shown again once it's saved and is left out of the audit log; like
the secrets it's encrypted if [encryption](#encryption) is configured. To keep it out of the database, set it with an
environment variable instead.

The ASP.NET Core data protection keys (for the login cookies) are kept in the database too, so all instances share them
and they survive container updates.

### Encryption

Configure a key-encryption key (KEK) so that the sensitive data in the database is encrypted: the secret values and
files (with their versions), the SendGrid API key, the private keys of the generated
[token certificates](#token-certificates) and the data protection keys. Without one it's stored unencrypted, readable
by anyone with access to the database or a backup of it, and the server logs a warning on startup.

The KEK is kept outside the database: either a random 256-bit key or a certificate with an RSA key (a PFX file or a
certificate in the certificate store, configured like the [token certificates](#token-certificates)):

```sh
# a key, e.g. from a secret store
Credible__Encryption__Key=$(openssl rand -base64 32)

# or a certificate
Credible__Encryption__Certificate__Path=/certs/encryption-key.pfx
Credible__Encryption__Certificate__Password=...
```

The values are encrypted with AES-256-GCM by data keys that are stored in the database, wrapped by the KEK.

You can start without a KEK, e.g. to try Credible out, and configure one later: on the next start the data stored so
far is encrypted. The unencrypted data protection keys are replaced, so everyone has to sign in again and the links in
password reset and confirmation mails sent before stop working. The data stored before stays readable in the backups
taken until then, and possibly in the database files (e.g. SQLite keeps deleted pages until `VACUUM`): if those may
have leaked, change the secrets themselves.

- **Keep the KEK safe and backed up.** Without it the encrypted data can't be read: once the database holds encrypted
  data, the server refuses to start without the KEK (or with a different one).
- **Rotating the KEK:** configure the new key or certificate as the current one and the old one as `PreviousKey` or
  `PreviousCertificate` (either kind, e.g. to switch from a key to a certificate), then restart. On startup everything
  the old KEK wraps is wrapped with the new one; the values themselves don't change. The server then logs that the
  previous KEK isn't used anymore: once all instances run with the new configuration, remove it. Rotate again only
  after that.
- Encryption can't be turned off again once data is encrypted.

### Transport encryption

Behind a reverse proxy that terminates TLS, anything that logs or inspects request and response bodies (debug logging,
a WAF, an APM agent) would see the secrets. So the sensitive values travel encrypted between the CLI or the admin UI and
the server itself: secret values and files (also their versions), transform output, generated client private keys
and passwords, and the SendGrid API key. Everything else stays readable JSON.

The client starts a session with an ephemeral key exchange (ECDH P-256) and gets a session ticket that only the server
can read (protected by ASP.NET Core data protection, like the login cookies); it sends the ticket with every API call.
The sensitive values are then sealed with AES-256-GCM, in JSON as `{"$sealed": "..."}`. There's no key to configure.

- `Credible:TransportEncryption:Mode` is `Required` by default (`Optional` in the Development environment): API calls
  without a session that would send or receive sensitive values are refused with a `400` (other calls, e.g. listing
  folders, still work with curl). `Optional` also serves them unencrypted. With a session, sensitive values must be
  encrypted in either mode.
- The API docs (`/docs/`) are only available in the Development environment.
- Not covered: headers (e.g. the bearer token, a file's name in `Content-Disposition`), URLs and the sign-in endpoints
  (`/connect/*`); TLS still protects them up to the proxy.

> [!WARNING]
> The credentials aren't covered either: the access and refresh tokens, and the password of the admin UI's login.
> Someone who can read them in the proxy's logs can sign in and start their own session, so keep `/connect/*` and
> `/Identity/*` bodies and the `Authorization` header out of the proxy's logs. The CLI doesn't send a secret: its client
> assertion is only valid for a few minutes and only once (see [Client keys](#client-keys)).

### Token certificates

The server signs and encrypts the tokens it issues (for the admin UI and the CLI) with two certificates. By default it
generates them and stores them in the database, so they survive restarts and container updates and are shared by all
instances. A generated certificate is valid for a year; 30 days before it expires the server generates the next one,
which is used from the following day on, and keeps the old one until it expires, so issued tokens stay valid.

The private keys of the generated certificates are stored in the database, encrypted only if
[encryption](#encryption) is configured: otherwise anyone who can read the database can issue valid tokens. You can
also configure your own certificates instead, as PFX files or by thumbprint (see the settings above). Each certificate
needs an RSA key; create them e.g. with OpenSSL:

```sh
openssl req -x509 -newkey rsa:2048 -sha256 -nodes -days 3650 -subj "/CN=Credible Signing" \
  -addext "keyUsage=critical,digitalSignature" -keyout signing.key -out signing.crt
openssl pkcs12 -export -in signing.crt -inkey signing.key -out signing.pfx

openssl req -x509 -newkey rsa:2048 -sha256 -nodes -days 3650 -subj "/CN=Credible Encryption" \
  -addext "keyUsage=critical,keyEncipherment" -keyout encryption.key -out encryption.crt
openssl pkcs12 -export -in encryption.crt -inkey encryption.key -out encryption.pfx
```

```sh
Credible__Authentication__SigningCertificate__Path=/certs/signing.pfx
Credible__Authentication__SigningCertificate__Password=...
Credible__Authentication__EncryptionCertificate__Path=/certs/encryption.pfx
Credible__Authentication__EncryptionCertificate__Password=...
```

In the Docker image the server runs as the user `app` (UID 1654), which needs to be able to read the mounted files.
Keep the PFX files and their passwords secret: anyone with the signing certificate can issue valid tokens. Configured
certificates aren't rotated; replacing one invalidates the tokens issued with the old one.

### First sign-in

On every start the server writes a new admin token to stdout:

```
Token for administrative access (use as password): <token>
```

Sign in to the admin UI with any email address and this token as the password. If there's no user with that address,
it's created without a password, and the user is made an administrator. Set a password under your account's
"Password" page (or use "Forgot your password?"), since the token changes on every restart. Then create the users, user groups and clients, and give them
permissions on the folders. Keep the server's output private: anyone with the token can sign in as an administrator
until the server restarts.

## CLI

The CLI is a single executable, `credible`. Install it with the install script, which downloads the release for your
platform, checks it against the release's `checksums.txt` and puts it in `~/.local/bin` (Linux, macOS) or
`%LOCALAPPDATA%\Programs\credible` (Windows):

```sh
curl -fsSL https://raw.githubusercontent.com/loreggia/credible/main/scripts/install/install.sh | sh
```

```powershell
irm https://raw.githubusercontent.com/loreggia/credible/main/scripts/install/install.ps1 | iex
```

The scripts take a version and a directory (`sh -s -- --version 1.2.0 --dir /usr/local/bin`; `-Version` and
`-InstallDir` in PowerShell, which also takes `-AddToPath`), or the environment variables `CREDIBLE_VERSION` and
`CREDIBLE_INSTALL_DIR`. On GitHub Actions and Azure DevOps they add the directory to the `PATH` of the next steps.

Or download the archive for your platform from the [Releases](https://github.com/loreggia/credible/releases) page:
`credible-cli-<os>-<arch>.tar.gz` for `linux-x64`, `linux-arm64`, `osx-x64` and `osx-arm64`, and
`credible-cli-win-x64.zip`. The Docker image [`loreggia/credible-cli`](https://hub.docker.com/r/loreggia/credible-cli)
(amd64 and arm64) has `credible` as its entrypoint, and also works on musl-based distributions such as Alpine, which
the binaries don't support.

`credible --help` lists the commands and their options, e.g. `credible secret get --help`.

`test-connection` checks the server URL and the credentials; `whoami` shows the server, the user or client the CLI
authenticates as, the environment and when the access token expires.

### Signing in

On a developer's machine, sign in as yourself, with your own permissions:

```sh
credible login --server https://credible.example.com
```

`login` opens the browser to sign in (the first time it asks whether the Credible CLI may use Credible as you), and
the browser comes back to the CLI on a port of `127.0.0.1`; with `--no-browser` it only shows the URL, to open in
another browser on the same computer. Without a browser (over SSH, in a container) or with
`--device`, it shows a URL and a code to enter on another device instead. The login is kept per server, so the
following commands just work, e.g. `credible run -- dotnet run`, until it's revoked or unused for 14 days. `logout`
revokes it on the server and deletes it.

The server becomes the profile's, and `--environment` with `login` its default environment, which is used only with
the profile's server (not with another one from a project's `credible.json` or `--server`). The profiles are in
`config.json` and the logins in `credentials.json`, in `%APPDATA%\credible` on Windows and `$XDG_CONFIG_HOME/credible`
(`~/.config/credible`) elsewhere, or in the directory of `CREDIBLE_CONFIG_DIR`. On Windows `credentials.json` is
encrypted for the current user (DPAPI); elsewhere only the current user can read it. The profile is `default`, or
another one with its own server and environment through `--profile` or `CREDIBLE_PROFILE`, e.g. `credible login
--profile work --server https://credible.work.example.com`.

In pipelines the CLI authenticates as a client created in the admin UI (see [Client keys](#client-keys)), with its
credentials as options or environment variables, e.g. pipeline secrets. A client's credentials win over a login.

### Configuration

Pass the server, the client's credentials and the environment as options, as environment variables, or in an
`appsettings.json` next to the executable:

| Option          | Environment variable                              |
| --------------- | ------------------------------------------------- |
| `--server`      | `Credible__Server__Url`                           |
| `--client-id`   | `Credible__Authentication__ClientId`              |
| `--client-key`  | `Credible__Authentication__ClientKey`             |
| `--environment` | `Credible__Environment` or `CREDIBLE_ENVIRONMENT` |
| `--manifest`    | `CREDIBLE_MANIFEST`                               |
| `--profile`     | `CREDIBLE_PROFILE`                                |

The server and the environment can also come from the project's `credible.json` (see below) and from the profile:
options win over environment variables, which win over `credible.json`, which wins over the profile, which wins over
`appsettings.json`. The CLI reuses its access token until shortly before it expires, so a command that makes several
requests authenticates once; with a login, the following commands reuse it too.

### Project secrets: `credible.json`, `run`, `export` and `pull`

A project lists the secrets it needs in a `credible.json` at its root. It's meant to be committed: it holds the
secrets' paths, not their values. The CLI uses the first `credible.json` in the current directory and its parents, or
the file of `--manifest` (`-m`) or `CREDIBLE_MANIFEST`. A manifest that can't be read fails every command with exit
code 2.

```jsonc
{
  "server": "https://credible.example.com", // optional
  "environment": "dev", // optional
  // environment variables for run and export: name -> secret path
  "env": { "ConnectionStrings__Db": "MyApp/Db", "API_KEY": "MyApp/ApiKey" },
  // file secrets for pull, paths relative to credible.json
  "files": [{ "secret": "MyApp/cert.pfx", "path": "certs/app.pfx" }],
  // transforms for pull: file is written, source (default: file) is transformed
  "transforms": [{ "transform": "MyApp/appsettings", "file": "appsettings.Local.json", "source": "appsettings.json" }],
}
```

`run` and `export` read all the secrets of `env`, plus those of `--env NAME=Folder/Secret` (repeatable; it wins over
an entry of the same name), in one request. If one of them can't be read, every problem is listed and nothing is
started or written; the exit code is the first one's (e.g. 30 for a missing secret, 32 for a revoked one).
`--fail-on-expired` fails for an expired value, as with `secret get`.

`credible run [--env NAME=path ...] -- <command> [args]` starts the command with the secrets added to its
environment, passes stdin, stdout and stderr through, and exits with the command's exit code (127 if it can't be
started). Ctrl+C goes to the command, and `run` waits for it to stop. For example `credible run -- dotnet run`,
`credible run -- npm run dev` or `credible run -- ./gradlew bootRun`.

`credible export [--format <format>] [--out <file>] [--env NAME=path ...]` writes all the secrets at once:

| Format                | Output                                                                                        |
| --------------------- | --------------------------------------------------------------------------------------------- |
| `dotenv` (default)    | `.env` lines, `NAME="value"`                                                                  |
| `shell`               | `export NAME='value'` statements, e.g. for `eval "$(credible export -f shell)"`               |
| `json`                | A JSON object of names and values                                                             |
| `properties`          | A Java `.properties` file (non-ASCII characters as `\uXXXX`)                                  |
| `github`              | Masks the values in the job log and adds them to `$GITHUB_ENV`, for the following steps       |
| `azure`               | Sets secret Azure DevOps pipeline variables                                                   |
| `teamcity`            | Sets `env.NAME` parameters of the TeamCity build; masked only if they are password parameters |
| `dotnet-user-secrets` | Merges them into the project's .NET user secrets, with `__` in names as `:`                   |

`--out` writes a file instead of stdout (`dotenv`, `shell`, `json`, `properties`); on Linux and macOS only the current
user can read it. Keep such files out of git. `dotenv`, `shell` and the pipeline formats need names of letters, digits
and underscores; `json`, `properties` and `dotnet-user-secrets` take any name, e.g. `spring.datasource.password`.
`dotnet-user-secrets` writes `%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json` (Windows) or
`~/.microsoft/usersecrets/<id>/secrets.json`, with the `UserSecretsId` of the project file in the current directory or
of `--user-secrets-id`, keeping the file's other entries.

`credible pull [--dry-run]` writes the files of `files` and runs the transforms of `transforms`, e.g. when deploying or
setting up a checkout. `--dry-run` lists what it would write. Like `secret get-file`, it writes the files with the
permissions of the umask (usually readable by everyone on Linux and macOS), so a service running as another user can
read them; to keep them to the current user, run it with `umask 077`, e.g. `(umask 077 && credible pull)`. A file secret
always replaces the file, so it gets these permissions each time; a transform's output that already exists keeps its
own.

### Client keys

Clients authenticate with a key pair instead of a secret (`private_key_jwt`, RFC 7523): for each token request the CLI
signs a short-lived client assertion (2 minutes, single use) with the client's private key, and the server only knows
the public key. The server refuses an assertion that was already used, or that is valid for longer than 10 minutes, so a
logged assertion is useless once it's used or expired. Client secrets aren't supported.

- **Creating a client** in the admin UI generates a key pair by default and shows the private key once; store it, e.g.
  as a pipeline secret. To keep the private key out of Credible altogether, create the key pair where the client runs
  and paste its public key (PEM or JWK) instead:

  ```sh
  openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -out client-key.pem
  openssl pkey -in client-key.pem -pubout
  ```

- Keys are ECDSA P-256 (ES256) or RSA with at least 2048 bits (RS256), unencrypted PEM (PKCS#8, SEC 1 or PKCS#1).
- `--client-key` / `Credible__Authentication__ClientKey` takes the PEM text or the path of a PEM file.
- **Rotating without downtime:** add a new key under "Manage keys", move the client to it, then remove the old key.
  **Regenerate key** replaces all keys with a new one at once, like a password reset: the old keys stop working right
  away.
- **Write on Clients means access to every client's secrets:** whoever can add a key to a client can authenticate as
  it, and the client's own keys keep working, so nothing breaks to give it away. Adding a key is recorded in the audit
  log; give Write on Clients only to the people who may act as any pipeline.

### Environments

Environments (e.g. `development`, `staging`, `production`) are managed in the admin UI; users need a role with Write
on Environments to change them, and everyone can list them. `environment list` writes their names, one per line.

A secret has a default value and can override it per environment, e.g. a different connection string in
`production`. `--environment` (`-e`) picks the environment whose values `secret get`, `run`, `export`, `pull` and
`transform` (for its placeholders) read: the environment's override if the secret has one, else the default value.
Without it, the default values are read. An unknown environment name fails like a missing secret.

A folder permission can be limited to environments, e.g. so that the client of a staging pipeline can't read the
`production` overrides. Pick the environments next to the permission's level in the folder's permissions; none
selected means all environments. A limited permission grants its level for the values of its environments, and at most
Read for everything else in the folder: its secrets and transforms, and their default values. So a client limited to
`staging` reads the staging overrides and the default values, and reading with `--environment production` fails with
`This client can't read values for production.` (exit code 12) instead of falling back to the default value. A user
whose Write is limited to `staging` can change the staging overrides, but not the default values, names, or other
environments' overrides, which they don't see. Limits work for users and groups too; levels from several permissions
(parent folders, groups) combine as before, using the permissions that count for the environment. Deleting an
environment deletes the permissions limited to it alone, after asking.

### Secrets

Secrets are addressed by their path, `<folder>/<subfolder>/<secret>` (case-insensitive), e.g. `Apps/Web/DbPassword`.
A secret holds either a text value or a file (e.g. a certificate); both can be overridden per environment.

`secret get --secret <path> [--format <format>] [--variable <name>]` outputs a secret's value:

| Format          | Output                                                                                         |
| --------------- | ---------------------------------------------------------------------------------------------- |
| `raw` (default) | The value on stdout                                                                            |
| `github`        | Masks the value in the job log and adds it to `$GITHUB_ENV`, for the following steps           |
| `azure`         | Sets a secret Azure DevOps pipeline variable (`##vso[task.setvariable ...;issecret=true]`)     |
| `dotenv`        | A `.env` line, `NAME="value"`                                                                  |
| `shell`         | An `export NAME='value'` statement, e.g. for `eval "$(credible secret get ...)"`               |
| `teamcity`      | Sets the `env.NAME` parameter of the TeamCity build; masked only if it is a password parameter |

Every format except `raw` needs `--variable`.

`secret get-file --secret <path> [--out <path>]` downloads the file of a file secret. `--out` is a file path, a
directory (keeping the file's name) or `-` for stdout; by default the file is saved with its name in the current
directory. `--file` is no longer needed and is ignored. `secret get` on a file secret, and `secret get-file` on a
value secret, fail with exit code 2.

Every value that's set is kept as a version, counted per secret and environment (the default value and each
override separately). `secret versions --secret <path>` lists the versions for `--environment`, newest first, one per
line: number, date, author and `current`, separated by tabs. `secret get` and `secret get-file` take `--version <n>`
to read an older version; reading one is recorded in the audit log. In the admin UI, a saved value's history shows its
versions, and restoring one saves it again as the newest version. The server keeps `Credible:Secrets:MaxVersions`
versions of each value and removes older ones every hour.

A value that leaked or must not be used anymore can be revoked in the admin UI: the current version of the default
value or of one override, so the other environments keep working. Reading a revoked value fails with `410 Gone`, and
`secret get` and `secret get-file` exit with code 32. Setting a new value replaces it (as a new version), or the
revocation can be undone. The history keeps which versions were revoked; those can't be read or restored.

The default value and each override can have an expiry date, so rotations aren't missed. An expired value is still
served: the response says when it expires (also in the `X-Credible-Expires-At` and `X-Credible-Expired` headers), and
`secret get`, `secret get-file`, `run`, `export` and `pull` print a warning to stderr for a value that expires within
`Credible:Secrets:ExpiryWarningDays` or has expired, e.g. `WARN Apps/Db expires in 6 days.`. Pass `--fail-on-expired`
to exit with code 33 instead for an expired value. With `Credible:Secrets:BlockExpired` the server refuses expired
values like revoked ones. Once a day the server mails the folder's writers (or
`Credible:Secrets:ExpiryNotificationRecipients`) when a value starts to expire soon and when it has expired, once
each; changing the expiry starts over. The admin UI shows the expiry in the folder view, can list only the values
that expire soon, and the home page lists them across the folders you can read.

Files used to be attached to secrets. When upgrading, a secret without a value and with exactly one file becomes
a file secret with the same name. Every other file becomes a file secret of its own in the same folder, named after
the file, or `<file> (<secret>)` (e.g. `cert.pfx (Api)`) if the folder already has a secret or another file with
that name. Pipelines that downloaded such a file need the new path, e.g. `Apps/Api/cert.pfx` instead of `Apps/Api`
with `--file cert.pfx`.

### Listing

`folder list`, `secret list [--folder <path>]` and `transform list [--folder <path>]` write one path or name per line, e.g. `Apps/Web/ConnectionString`,
which can be passed to `secret get --secret` or `transform -t`. Only the folders, secrets and transforms the client can read are listed.

### Search

`search <query> [--take <n>]` writes the path of each folder, secret and transform the client can read that matches
the query, one per line, e.g. `credible search "is:expiring env:production"` in a scheduled pipeline. The admin UI
searches the same way from the box in the header (Ctrl+K or `/`), which shows the first results as you type, and on
its search page, whose URL can be bookmarked; for users with the permissions it also finds users, user groups,
clients and roles.

The words of a query have to be in the name or path, ignoring case; secrets are never found by their value. Operators
narrow it down, a leading `-` negates one, and values with spaces are quoted:

| Operator                                      | Finds                                                                                    |
| --------------------------------------------- | ---------------------------------------------------------------------------------------- |
| `type:folder\|secret\|value\|file\|transform` | That type (also `user`, `group`, `client` and `role` in the UI); several are any of them |
| `in:Apps/Web`                                 | Items in the folder and its subfolders; several are any of them                          |
| `env:production`                              | Secrets with an override in the environment; the status operators then look at it        |
| `is:active\|expiring\|expired\|revoked`       | Secrets by status; `expiring` is within `ExpiryWarningDays`, expired values included     |
| `expires:<14d`, `expires:>2027-01-01`         | Secrets by expiry: `<` or `>` a date (UTC) or a duration from now (`h`, `d`, `w`)        |
| `updated:<30d`                                | Items changed less (`<`) or more (`>`) than 30 days ago, or before or after a date       |
| `by:jane`                                     | Items created or changed by a user or client whose name contains it                      |

An unknown operator or an invalid value is an error (exit code 2).

### Transforms

`transform -t <transform> -f <file> [-o <out-file>]` runs a transform defined in the admin UI on a file. The transform
is given by its path, e.g. `Apps/Web/appsettings`, or its UID; a name without a folder works while only one transform
the client can read has that name. Secret placeholders `${secret:<folder>/<secret>}`, e.g.
`${secret:Apps/Web/ConnectionString}`, are replaced with the secret values, both in the file and in the values of the
transform steps; `${secret:<secret>}` is a secret in the transform's own folder. Values set by a step are escaped by it
(e.g. as a JSON string), values in the file are inserted as they are. The client needs read permission on the
folders; if a secret can't be read the transform fails and the file is left unchanged. Pass `--keep-variables` to
leave the placeholders as they are. A revoked secret fails the transform too, unless you pass `--skip-revoked`: its
placeholders are then left as they are and a warning names it. Expired and soon-expiring secrets add a warning;
`--fail-on-expired` fails the transform on an expired one.

The result is written with the file's encoding (UTF-8 without BOM if the file has no byte order mark), line
endings and trailing newline.

Transforms are stored in folders, next to the secrets, and use the folder permissions: Read to list and run one,
Write to change it. Creating, viewing and editing them is done in the admin UI. Transforms created before they were
stored in folders were moved to a root folder named `Transforms`: the users and groups whose roles granted the former
Transforms area got the same level on it, and all clients Read.

A transform is a list of steps, each run by one of these handlers:

| Handler    | Changes                                                                                              |
| ---------- | ---------------------------------------------------------------------------------------------------- |
| `JSON`     | The value at a JSONPath, e.g. `$.ConnectionStrings.Db`                                               |
| `XML`      | The elements, attributes or text nodes selected by an XPath, e.g. `//add[@key='Db']/@value`          |
| `KeyValue` | The value of a key in a `key=value` file such as `.env` or `.properties`; can add the key if missing |
| `Text`     | Text matched literally or by a regular expression                                                    |

Except for `JSON`, which re-serializes the document, the handlers keep the rest of the file as it is.

### Exit codes

Errors are written to stderr, and the exit code tells a pipeline what went wrong:

| Code | Meaning                                                                              |
| ---- | ------------------------------------------------------------------------------------ |
| 0    | Success                                                                              |
| 1    | Unknown error                                                                        |
| 2    | Invalid arguments                                                                    |
| 10   | Could not connect to the server (unreachable, TLS error, timeout)                    |
| 11   | Authentication failed (wrong client ID or key, expired login, or the token rejected) |
| 12   | Permission denied (no access to the folder, or not for the environment)              |
| 13   | The server rejected or failed the request                                            |
| 20   | File not found (the input file of `transform` or `pull`)                             |
| 21   | The transform failed                                                                 |
| 22   | Transform not found                                                                  |
| 30   | Secret not found (or it has no value for the environment)                            |
| 31   | Folder not found (or not readable)                                                   |
| 32   | The secret's value is revoked                                                        |
| 33   | The secret's value has expired (with `--fail-on-expired`)                            |
| 127  | The command of `run` could not be started (otherwise `run` exits with its exit code) |

### Pipeline examples

GitHub Actions, with the client's credentials in repository secrets:

```yaml
- name: Install the Credible CLI
  run: curl -fsSL https://raw.githubusercontent.com/loreggia/credible/main/scripts/install/install.sh | sh
- name: Get secrets
  env:
    Credible__Server__Url: https://credible.example.com
    Credible__Authentication__ClientId: ${{ secrets.CREDIBLE_CLIENT_ID }}
    Credible__Authentication__ClientKey: ${{ secrets.CREDIBLE_CLIENT_KEY }} # the private key's PEM
  run: |
    credible secret get --secret Apps/Web/DbPassword --format github --variable DB_PASSWORD
    credible transform -t appsettings -f ./publish/appsettings.json
- name: Deploy
  run: ./deploy.sh # DB_PASSWORD is set, and masked in the log
```

Azure DevOps, with the client ID in a pipeline variable and the private key as a secure file (`client-key.pem`), whose
path is passed:

```yaml
- task: DownloadSecureFile@1
  name: clientKey
  inputs:
    secureFile: client-key.pem
- script: curl -fsSL https://raw.githubusercontent.com/loreggia/credible/main/scripts/install/install.sh | sh
  displayName: Install the Credible CLI
- script: credible secret get --secret Apps/Web/DbPassword --format azure --variable DbPassword
  displayName: Get secrets
  env:
    Credible__Server__Url: https://credible.example.com
    Credible__Authentication__ClientId: $(CredibleClientId)
    Credible__Authentication__ClientKey: $(clientKey.secureFilePath)
- script: ./deploy.sh
  env:
    DB_PASSWORD: $(DbPassword)
```

# Credits

- [Docker](https://www.docker.com)
- [Fluent UI Blazor](https://www.fluentui-blazor.net/)
- [FluentValidation](https://fluentvalidation.net)
- [IdentityModel](https://github.com/IdentityModel/IdentityModel)
- [LibSassBuilder](https://github.com/johan-v-r/LibSassBuilder)
- [Microsoft .NET](https://github.com/dotnet)
- [Npgsql.EntityFrameworkCore.PostgreSQL](https://github.com/npgsql/efcore.pg)
- [OpenIddict](https://github.com/openiddict)
- [Quartz](https://www.quartz-scheduler.net)
- [Scalar](https://scalar.com/)
- [SendGrid](https://sendgrid.com)
- [Spectre.Console](https://github.com/spectreconsole/spectre.console)
- [SQLite](https://www.sqlite.org/index.html)
- [TUnit](https://github.com/thomhurst/TUnit)
