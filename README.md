# Credible

Credible is a secret/password manager server aimed for usage in CI/CD pipelines through its CLI access tool.

# Installation

## Server

### Docker

The easiest method to run the server is by using Docker.

See the [Docker Hub](https://hub.docker.com/r/loreggia/credible) page for more information.

### Selfhosted

You can also run the server directly. Download the server package from the [Releases](https://github.com/loreggia/credible/releases) page and run it using
`./Credible.Server`

## CLI

Download the CLI package from the [Releases](https://github.com/loreggia/credible/releases) page and run it using
`./Credible.CLI`

### Configuration

The CLI authenticates as a client created in the admin UI. Pass the server and the client's credentials as options,
or as environment variables (e.g. pipeline secrets), or in an `appsettings.json` next to the executable:

| Option            | Environment variable                     |
| ----------------- | ---------------------------------------- |
| `--server`        | `Credible__Server__Url`                  |
| `--client-id`     | `Credible__Authentication__ClientId`     |
| `--client-secret` | `Credible__Authentication__ClientSecret` |

### Listing

`folder list`, `secret list [--folder <path>]` and `transform list` write one path or name per line, e.g. `Apps/Web/ConnectionString`,
which can be passed to `secret get --secret`. Only folders and secrets the client can read are listed.

### Transforms

`transform -t <transform> -f <file> [-o <out-file>]` runs a transform defined in the admin UI on a file. Secret
placeholders `${secret:<folder>/<secret>}`, e.g. `${secret:Apps/Web/ConnectionString}`, are replaced with the
secret values, both in the file and in the values of the transform steps. Values set by a step are escaped by it
(e.g. as a JSON string), values in the file are inserted as they are. The client needs read permission on the
folders; if a secret can't be read the transform fails and the file is left unchanged. Pass `--keep-variables` to
leave the placeholders as they are.

Clients can list and run transforms. Creating, viewing and editing them is done in the admin UI.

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

| Code | Meaning                                                                      |
| ---- | ---------------------------------------------------------------------------- |
| 0    | Success                                                                      |
| 1    | Unknown error                                                                |
| 2    | Invalid arguments                                                            |
| 10   | Could not connect to the server (unreachable, TLS error, timeout)            |
| 11   | Authentication failed (wrong client ID or secret, or the token was rejected) |
| 12   | Permission denied (the client has no access to the folder)                   |
| 13   | The server rejected or failed the request                                    |
| 20   | File not found (the input file of `transform`, or a file of a secret)        |
| 21   | The transform failed                                                         |
| 22   | Transform not found                                                          |
| 30   | Secret not found                                                             |
| 31   | Folder not found (or not readable)                                           |

# Usage

## Configuration

TODO

# Builds

[![CI](https://github.com/loreggia/credible/actions/workflows/ci.yml/badge.svg)](https://github.com/loreggia/credible/actions/workflows/ci.yml)
[![pre-release](https://github.com/loreggia/credible/actions/workflows/pre-release.yml/badge.svg)](https://github.com/loreggia/credible/actions/workflows/pre-release.yml)
[![release](https://github.com/loreggia/credible/actions/workflows/tagged-release.yml/badge.svg)](https://github.com/loreggia/credible/actions/workflows/tagged-release.yml)

# Credits

- [Docker](https://www.docker.com)
- [FluentValidation](https://fluentvalidation.net)
- [IdentityModel](https://github.com/IdentityModel/IdentityModel)
- [LibSassBuilder](https://github.com/johan-v-r/LibSassBuilder)
- [Microsoft .NET](https://github.com/dotnet)
- [MudBlazor](https://mudblazor.com/)
- [Npgsql.EntityFrameworkCore.PostgreSQL](https://github.com/npgsql/efcore.pg)
- [OpenIddict](https://github.com/openiddict)
- [Quartz](https://www.quartz-scheduler.net)
- [Scalar](https://scalar.com/)
- [SendGrid](https://sendgrid.com)
- [Spectre.Console](https://github.com/spectreconsole/spectre.console)
- [SQLite](https://www.sqlite.org/index.html)
- [TUnit](https://github.com/thomhurst/TUnit)
