# Commands

`credible --help` lists the commands, and `credible <command> --help` their options. Every command also takes the
[global options](./configuration) (`--server`, `--environment`, `--client-id`, `--client-key`, `--manifest`,
`--profile`, `--verbose`). Errors are written to stderr, and the [exit code](./exit-codes) tells a pipeline what went
wrong.

| Command                                                          | Does                                                               |
| ---------------------------------------------------------------- | ------------------------------------------------------------------ |
| [`login`, `logout`](#login-logout)                               | Signs you in or out                                                |
| [`whoami`](#whoami)                                              | Shows who the CLI authenticates as                                 |
| [`test-connection`](#test-connection) (`tc`)                     | Checks the server URL and the credentials                          |
| [`run`](./manifest#run)                                          | Runs a command with the project's secrets as environment variables |
| [`export`](./manifest#export)                                    | Writes the project's secrets at once                               |
| [`pull`](./manifest#pull)                                        | Writes the project's file secrets and runs its transforms          |
| [`secret get`](#secret-get)                                      | Outputs a secret's value                                           |
| [`secret get-file`](#secret-get-file)                            | Downloads a file secret                                            |
| [`secret versions`](#secret-versions)                            | Lists the versions of a secret's value                             |
| [`secret set`](#secret-set)                                      | Sets a secret's value, creating the secret if needed               |
| [`secret delete`](#changing-secrets)                             | Deletes a secret                                                   |
| [`secret revoke`, `unrevoke`](#changing-secrets)                 | Revokes a secret's value, or undoes it                             |
| [`secret rename`, `move`](#changing-secrets)                     | Renames a secret or moves it to another folder                     |
| [`secret list`](#listing)                                        | Lists the secrets                                                  |
| [`folder list`](#listing)                                        | Lists the folders                                                  |
| [`folder create`, `delete`, `rename`, `move`](#changing-folders) | Creates, deletes, renames or moves a folder                        |
| [`transform list`](#listing)                                     | Lists the transforms                                               |
| [`environment list`](#environment-list)                          | Lists the environments                                             |
| [`transform`](#transform)                                        | Runs a transform on a file                                         |
| [`search`](#search)                                              | Searches folders, secrets and transforms                           |
| [`update`](#update)                                              | Updates the CLI, or checks for a newer version                     |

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

## `secret set`

```sh
credible secret set --secret <path> (--stdin | --value <value> | --file <path>) [--kind value|file]
                    [--expires <date|duration>] [--no-create] [--create-folders]
```

Sets a secret's value: the default value, or with `--environment` that environment's override (the other values stay
as they are). A secret that doesn't exist is created, a value secret or, with `--file`, a file secret; `--no-create`
only changes an existing one and fails with exit code 30 otherwise. `--create-folders` creates the folders of the path
that don't exist (like `mkdir -p`); without it, a missing folder fails with exit code 31.

The value comes from exactly one of:

- `--stdin`: read from stdin, without one trailing line break, e.g. `echo "$TOKEN" | credible secret set --secret
Apps/Token --stdin`. Use this one: the value stays out of the process list and the shell history.
- `--value`: on the command line, visible to other processes and kept in the shell history.
- `--file`: uploads the file as the value of a file secret.

Every value that's set is a new [version](../concepts/secrets#versions); setting the value it already has changes
nothing, unless it's revoked: setting a value replaces a revoked one, even with the same value, so it can be read
again. `--expires` sets when the value expires, as a date or date and time (`2027-03-01`, `2027-03-01T12:00:00Z`; UTC
without an offset) or a duration from now (`90d`, `12h`, `30m`); without it the new value doesn't expire. A value
that doesn't fit the secret's kind (`--file` for a value secret, or the other way round) fails with exit code 34.

It needs Write on the folder; an environment's override needs Write for that environment, and creating a secret or
folder Write on the folder (see [permissions](../concepts/folders-and-permissions)). On success it writes nothing;
with `--verbose` it logs the version.

## Changing secrets

```sh
credible secret delete   --secret <path> [--yes]
credible secret revoke   --secret <path> [--reason <text>]
credible secret unrevoke --secret <path>
credible secret rename   --secret <path> <name>
credible secret move     --secret <path> <folder>
```

- `delete` deletes the secret with all its values and versions. It asks first on a terminal; `--yes` (`-y`) skips the
  question and is needed where nobody can answer, e.g. in a pipeline (exit code 2 without it).
- `revoke` revokes the current value (with `--environment`, that environment's override), e.g. because it leaked:
  reading it fails with exit code 32 until a new value is set or `unrevoke` undoes it. Revoking a revoked value, or
  undoing a revocation that isn't there, fails with exit code 34.
- `rename` gives the secret a new name in its folder, `move` puts it in another folder (a path relative to the scope,
  like `--secret`). Its values and versions stay with it; paths that refer to it, in manifests and transforms, have to
  be changed too. A name that's taken fails with exit code 34; moving needs Write on both folders.

They find the secret by its path among the secrets of its folder, so they work on a revoked or expired value too, and
write nothing on success.

## Changing folders

```sh
credible folder create <path> [--parents]
credible folder delete <path> [--recursive] [--yes]
credible folder rename <path> <name>
credible folder move   <path> <parent>
```

- `create` creates the folder; its parent has to exist unless `--parents` (`-p`), which also creates the missing
  parents and doesn't fail if the folder exists. An existing folder fails with exit code 34 otherwise. A top folder
  needs Write on the Folders area, a subfolder Write on its parent.
- `delete` deletes an empty folder; one with subfolders, secrets or transforms only with `--recursive` (`-r`), which
  deletes them with it (exit code 34 without it). It asks first like `secret delete`, `--yes` skips the question.
- `rename` gives the folder a new name, `move` puts it into another folder, or at the top level with `/`. A name
  that's taken among the new siblings fails with exit code 34. Moving needs Write on the folder and where it goes.

Paths are relative to the [scope](./manifest#scope), like those of the other commands.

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

Writes the names of the [environments](../concepts/environments), one per line, in the order of the Environments page.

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
