# Commands

`credible --help` lists the commands, and `credible <command> --help` their options. Every command also takes the
[global options](./configuration) (`--server`, `--environment`, `--client-id`, `--client-key`, `--manifest`,
`--profile`, `--verbose`). Errors are written to stderr, and the [exit code](./exit-codes) tells a pipeline what went
wrong.

| Command                                      | Does                                                               |
| -------------------------------------------- | ------------------------------------------------------------------ |
| [`login`, `logout`](#login-logout)           | Signs you in or out                                                |
| [`whoami`](#whoami)                          | Shows who the CLI authenticates as                                 |
| [`test-connection`](#test-connection) (`tc`) | Checks the server URL and the credentials                          |
| [`run`](./manifest#run)                      | Runs a command with the project's secrets as environment variables |
| [`export`](./manifest#export)                | Writes the project's secrets at once                               |
| [`pull`](./manifest#pull)                    | Writes the project's file secrets and runs its transforms          |
| [`secret get`](#secret-get)                  | Outputs a secret's value                                           |
| [`secret get-file`](#secret-get-file)        | Downloads a file secret                                            |
| [`secret versions`](#secret-versions)        | Lists the versions of a secret's value                             |
| [`secret list`](#listing)                    | Lists the secrets                                                  |
| [`folder list`](#listing)                    | Lists the folders                                                  |
| [`transform list`](#listing)                 | Lists the transforms                                               |
| [`environment list`](#environment-list)      | Lists the environments                                             |
| [`transform`](#transform)                    | Runs a transform on a file                                         |
| [`search`](#search)                          | Searches folders, secrets and transforms                           |
| [`update`](#update)                          | Updates the CLI, or checks for a newer version                     |

The aliases: `s` for `secret`, `t` for `transform`, `env` for `environment`, and `ls` for `list`.

## `login`, `logout`

```sh
credible login [--server <url>] [--environment <name>] [--device | --no-browser]
credible logout
```

Signs you in as yourself and keeps the login for the server, or revokes it. See
[Authentication](./authentication#signing-in-as-yourself).

| Option         | Description                                                                         |
| -------------- | ----------------------------------------------------------------------------------- |
| `--device`     | Sign in on another device: shows a URL and a code to enter there                    |
| `--no-browser` | Don't open the browser: shows the sign-in URL to open in a browser on this computer |

## `whoami`

Shows the server, the user or client the CLI authenticates as, the environment and when the access token expires.

## `test-connection`

Checks the server URL and the credentials.

## `secret get`

```sh
credible secret get --secret <path> [--format <format>] [--variable <name>] [--version <n>] [--fail-on-expired]
```

Outputs a secret's value, for the environment of `--environment`:

| Format          | Output                                                                                         |
| --------------- | ---------------------------------------------------------------------------------------------- |
| `raw` (default) | The value on stdout                                                                            |
| `github`        | Masks the value in the job log and adds it to `$GITHUB_ENV`, for the following steps           |
| `azure`         | Sets a secret Azure DevOps pipeline variable (`##vso[task.setvariable ...;issecret=true]`)     |
| `dotenv`        | A `.env` line, `NAME='value'` (quoting as for [`export`](./manifest.md#export))                |
| `shell`         | An `export NAME='value'` statement, e.g. for `eval "$(credible secret get ...)"`               |
| `teamcity`      | Sets the `env.NAME` parameter of the TeamCity build; masked only if it is a password parameter |

| Option                | Description                                                                                     |
| --------------------- | ----------------------------------------------------------------------------------------------- |
| `--secret` (required) | The secret's path, `<folder>/<subfolder>/<secret>`, relative to the [scope](./manifest#scope)   |
| `--format`, `-f`      | The format above                                                                                |
| `--variable`, `-var`  | The name of the variable to set; required for every format except `raw`                         |
| `--version`           | A [version](../concepts/secrets#versions) to read instead of the current one                    |
| `--fail-on-expired`   | Fail (exit code 33) instead of warning when the value has [expired](../concepts/secrets#expiry) |

`secret get` on a file secret fails with exit code 2.

## `secret get-file`

```sh
credible secret get-file --secret <path> [--out <path>] [--version <n>] [--fail-on-expired]
```

Downloads the file of a file secret. `--out` (`-o`) is a file path, a directory (keeping the file's name) or `-` for
stdout; by default the file is saved with its name in the current directory, with the permissions of the umask (see
[`pull`](./manifest#pull)). `--version` and `--fail-on-expired` work as with `secret get`. `--file` is no longer
needed and is ignored. `secret get-file` on a value secret fails with exit code 2.

## `secret versions`

```sh
credible secret versions --secret <path>
```

Lists the [versions](../concepts/secrets#versions) of the secret's value for `--environment`, newest first, one per
line: number, date, author and `current`, separated by tabs.

## Listing

```sh
credible folder list
credible secret list [--folder <path>]
credible transform list [--folder <path>]
```

Write one path per line, e.g. `Apps/Web/ConnectionString`, which can be passed to `secret get --secret` or
`transform -t`. Only the folders, secrets and transforms the client can read are listed, with their full paths, even
when the client can't read a parent folder. `--folder` lists only those of a folder, e.g. `Parent/Child` (for
transforms, also those of its subfolders); `secret list --folder` with a folder the client sees only as a parent exits
with [exit code 12](./exit-codes) (permission denied).

With a [scope](./manifest#scope), they list the scope's folder and its subfolders, with paths relative to it.
`--folder` is relative to the scope as well; `--folder /Other` lists `Other` from the root, with absolute paths
(`/Other/Key`), and `--folder /` everything the client can read.

## `environment list`

Writes the names of the [environments](../concepts/environments), one per line, in their sort order.

## `transform`

```sh
credible transform -t <transform> -f <file> [-o <out-file>] [--keep-variables] [--skip-revoked] [--fail-on-expired]
```

Runs a [transform](../concepts/transforms) defined in the admin UI on a file, in place or into `--out-file`.

| Option                         | Description                                                                               |
| ------------------------------ | ----------------------------------------------------------------------------------------- |
| `--transform`, `-t` (required) | The transform's path, e.g. `Apps/Web/appsettings`, or its UID                             |
| `--file`, `-f` (required)      | The file to transform                                                                     |
| `--out-file`, `-o`             | Write the result to this file instead of changing the file                                |
| `--keep-variables`, `-k`       | Leave the secret placeholders as they are                                                 |
| `--skip-revoked`               | Leave the placeholders of revoked secrets as they are, with a warning, instead of failing |
| `--fail-on-expired`            | Fail instead of warning when a secret value has expired                                   |

A transform name without a folder works while only one transform the client can read has that name.

## `search`

```sh
credible search <query> [--take <n>]
```

Writes the path of each folder, secret and transform the client can read that matches the query, one per line, e.g.
`credible search "is:expiring env:production"`. The paths are always full paths: the [scope](./manifest#scope) doesn't
apply. `--take` is the most results per type (1–100, default 100). See
[Search](../concepts/search) for the query's operators.

## `update`

```sh
credible update [--check | --version <X.Y.Z>]
```

Updates the CLI to the latest release, from the same releases as the [install script](./installation): it downloads the
archive for your platform, checks it against the release's `checksums.txt` and replaces the executable.

| Option              | Description                                                                                        |
| ------------------- | -------------------------------------------------------------------------------------------------- |
| `--check`           | Only check for a newer version: exit code 0 when up to date, 40 when one is available              |
| `--version <X.Y.Z>` | Install this version instead of the latest one, also an older one, e.g. to go back after an update |

See [Updating](./installation#updating).
