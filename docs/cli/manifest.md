# Project secrets: `credible.json`

A project lists the secrets it needs in a `credible.json` at its root. It's meant to be committed: it holds the
secrets' paths, not their values. [`run`](#run), [`export`](#export) and [`pull`](#pull) read it.

The CLI uses the first `credible.json` in the current directory and its parents, or the file (or directory) of
`--manifest` (`-m`) or `CREDIBLE_MANIFEST`. A manifest that can't be read fails every command with exit code 2.

```jsonc
{
  "server": "https://credible.example.com", // optional
  "environment": "dev", // optional
  "scope": "MyApp", // optional: the folder the secret and transform paths are relative to
  // environment variables for run and export: name -> secret path
  "env": { "ConnectionStrings__Db": "Db", "API_KEY": "ApiKey", "SHARED_KEY": "/Shared/ApiKey" },
  // file secrets for pull, paths relative to credible.json
  "files": [{ "secret": "cert.pfx", "path": "certs/app.pfx" }],
  // transforms for pull: file is written, source (default: file) is transformed
  "transforms": [{ "transform": "appsettings", "file": "appsettings.Local.json", "source": "appsettings.json" }],
}
```

`server` and `environment` rank between the environment variables and the profile, see
[Configuration](./configuration).

## Scope

`scope` is a folder that the paths of secrets and transforms are relative to, so they don't all repeat it: with
`"scope": "MyApp"`, `Db` is `MyApp/Db` and `Sub/Key` is `MyApp/Sub/Key`. A path that starts with `/` is absolute:
`/Shared/ApiKey` is `Shared/ApiKey`, whatever the scope.

The scope applies to every command run with the manifest, not only to its entries: `--env` of `run` and `export`,
`--secret` of the `secret` commands, `--transform` of `transform` (a UID stays a UID) and the
[`list` commands](./commands#listing), which list what's in the scope's folder, with paths relative to it. The
placeholders inside a transform (`${secret:Folder/Name}`) are resolved by the server and always take full paths.
Error messages show the full path that was looked up.

`--scope` and `CREDIBLE_SCOPE` win over `scope` (and work without a manifest too); `--scope /` turns it off. The
scope's folder isn't checked when the manifest is read: a scope that doesn't exist (or that the client can't read)
fails when a secret is read, like a missing secret.

## Reading the secrets

`run` and `export` read all the secrets of `env`, plus those of `--env NAME=Folder/Secret` (repeatable; it wins over
an entry of the same name), in one request. If one of them can't be read, every problem is listed and nothing is
started or written; the exit code is the first one's (e.g. 30 for a missing secret, 32 for a revoked one).
`--fail-on-expired` fails for an expired value, as with `secret get`.

## `run`

```sh
credible run [--env NAME=path ...] -- <command> [args]
```

Starts the command with the secrets added to its environment, passes stdin, stdout and stderr through, and exits with
the command's exit code (127 if it can't be started). Ctrl+C goes to the command, and `run` waits for it to stop. For
example `credible run -- dotnet run`, `credible run -- npm run dev` or `credible run -- ./gradlew bootRun`.

## `export`

```sh
credible export [--format <format>] [--out <file>] [--env NAME=path ...]
```

Writes all the secrets at once:

| Format                | Output                                                                                        |
| --------------------- | --------------------------------------------------------------------------------------------- |
| `dotenv` (default)    | `.env` lines, `NAME='value'` (see below)                                                      |
| `shell`               | `export NAME='value'` statements, e.g. for `eval "$(credible export -f shell)"`               |
| `json`                | A JSON object of names and values                                                             |
| `properties`          | A Java `.properties` file (non-ASCII characters as `\uXXXX`)                                  |
| `github`              | Masks the values in the job log and adds them to `$GITHUB_ENV`, for the following steps       |
| `azure`               | Sets secret Azure DevOps pipeline variables                                                   |
| `teamcity`            | Sets `env.NAME` parameters of the TeamCity build; masked only if they are password parameters |
| `dotnet-user-secrets` | Merges them into the project's .NET user secrets, with `__` in names as `:`                   |

`--out` (`-o`) writes a file instead of stdout (`dotenv`, `shell`, `json`, `properties`); it's replaced, and on Linux
and macOS only the current user can read it. Keep such files out of git.

`dotenv` single-quotes the values, which `.env` readers such as Node.js `--env-file`, the `dotenv` npm package and
Docker Compose read as they are, including `$`, `"` and `\`. A value with a single quote or a line break is written
double-quoted instead, with `\\`, `\"`, `\r` and `\n` escapes, which not every reader turns back into the value: Node.js
and `dotenv` only undo `\n`, and Compose expands `$` in double-quoted values. Vite and python-dotenv expand `$` even in single
quotes. See the [local development guides](../local/), and prefer `run` for such values.

`dotenv`, `shell` and the pipeline formats need names of letters, digits and underscores; `json`, `properties` and
`dotnet-user-secrets` take any name, e.g. `spring.datasource.password`.

`dotnet-user-secrets` writes `%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json` (Windows) or
`~/.microsoft/usersecrets/<id>/secrets.json`, with the `UserSecretsId` of the project file in the current directory or
of `--user-secrets-id`, keeping the file's other entries.

## `pull`

```sh
credible pull [--dry-run]
```

Writes the files of `files` and runs the [transforms](../concepts/transforms) of `transforms`, e.g. when deploying or
setting up a checkout. `--dry-run` lists what it would write, without reading secrets or writing files.

Like `secret get-file`, it writes the files with the permissions of the umask (usually readable by everyone on Linux
and macOS), so a service running as another user can read them; to keep them to the current user, run it with
`umask 077`, e.g. `(umask 077 && credible pull)`. A file secret always replaces the file, so it gets these permissions
each time; a transform's output that already exists keeps its own.
