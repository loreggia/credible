# Configuration

Pass the server, the client's credentials, the environment and the [scope](./manifest#scope) as options, as environment variables, or in an
`appsettings.json` next to the executable (with the environment variables' names, `:` for `__`):

| Option                | Environment variable                                          |
| --------------------- | ------------------------------------------------------------- |
| `--server`, `-s`      | `Credible__Server__Url`                                       |
| `--client-id`, `-ci`  | `Credible__Authentication__ClientId`                          |
| `--client-key`, `-ck` | `Credible__Authentication__ClientKey`                         |
| `--federated`         | `Credible__Authentication__Federated` or `CREDIBLE_FEDERATED` |
| `--environment`, `-e` | `Credible__Environment` or `CREDIBLE_ENVIRONMENT`             |
| `--manifest`, `-m`    | `CREDIBLE_MANIFEST`                                           |
| `--scope`             | `Credible__Scope` or `CREDIBLE_SCOPE`                         |
| `--profile`           | `CREDIBLE_PROFILE`                                            |

Every command takes these options, the other [keyless options](./authentication#keyless), and `--verbose` (`-v`) for verbose logging output.

The server and the environment can also come from the project's [`credible.json`](./manifest) and from the
[profile](#profiles): options win over environment variables, which win over `credible.json`, which wins over the
profile, which wins over `appsettings.json`. The scope can come from `credible.json` too, but not from the profile.

## Profiles

[`credible login`](./authentication#signing-in-as-yourself) stores the server in the profile, and `--environment`
with `login` as its default environment, which is used only with the profile's server (not with another one from a
project's `credible.json` or `--server`).

The profile is `default`, or another one with its own server and environment through `--profile` or
`CREDIBLE_PROFILE`, e.g.:

```sh
credible login --profile work --server https://credible.work.example.com
```

## Files

The profiles are in `config.json` and the logins in `credentials.json`, in `%APPDATA%\credible` on Windows and
`$XDG_CONFIG_HOME/credible` (`~/.config/credible`) elsewhere, or in the directory of `CREDIBLE_CONFIG_DIR`. On Windows
`credentials.json` is encrypted for the current user (DPAPI); elsewhere only the current user can read it.

`config.json` also takes `"updateCheck": false` (next to `"profiles"`), which turns off the hint about a newer release
of the CLI, as `CREDIBLE_NO_UPDATE_CHECK=1` does; `update-check.json` in the same directory keeps when the CLI last
looked for one (see [Updating](./installation#updating)).
