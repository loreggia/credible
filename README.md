# Credible

[![Release](https://github.com/loreggia/credible/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/loreggia/credible/actions/workflows/release.yml)
[![GitHub release](https://img.shields.io/github/v/release/loreggia/credible)](https://github.com/loreggia/credible/releases/latest)

Credible is a secret/password manager server aimed for usage in CI/CD pipelines through its CLI access tool.

- The **server** stores secrets (values and files) in folders, with permissions per user, user group and client.
  It hosts the admin UI and the API, and is its own OpenID Connect provider.
- The **CLI** fetches secrets in a pipeline, as a client with a key pair, or on a developer's machine, as the signed-in
  user, and injects them into environment variables and files.

> [!WARNING]
> Credible is in early development and not ready for production use yet. Don't use it for secrets that matter: it
> hasn't had a security review, and until version 1.0 a new version can change the API, the CLI, the configuration
> and the database without a migration path.

**Documentation: [credible.lloreggia.ch](https://credible.lloreggia.ch/)**

# Quick start

Run the server ([`loreggia/credible`](https://hub.docker.com/r/loreggia/credible) on Docker Hub; it needs HTTPS: the [getting-started guide](https://credible.lloreggia.ch/guide/getting-started) sets
it up locally with a development certificate), sign in with the admin token from its output, and create a folder with
a secret. Then install the CLI and use the secret:

```sh
curl -fsSL https://credible.lloreggia.ch/install.sh | sh    # Windows: irm https://credible.lloreggia.ch/install.ps1 | iex
credible login --server https://credible.example.com
credible run --env GREETING=Demo/Greeting -- sh -c 'echo "$GREETING"'
```

In a pipeline the CLI authenticates as a client with a key pair instead:

```sh
export Credible__Server__Url=https://credible.example.com
export Credible__Authentication__ClientId=my-pipeline
export Credible__Authentication__ClientKey="$CLIENT_KEY_PEM"
credible secret get --secret Apps/Web/DbPassword --format github --variable DB_PASSWORD
```

# Documentation

- [Get started](https://credible.lloreggia.ch/guide/getting-started): a server and the CLI on your machine
- [Server](https://credible.lloreggia.ch/server/installation): installation, configuration, encryption, upgrading
- [Concepts](https://credible.lloreggia.ch/concepts/folders-and-permissions): folders and permissions, secrets,
  environments, transforms, clients
- [CLI](https://credible.lloreggia.ch/cli/installation): installation, authentication, `credible.json`, commands
- [Pipelines](https://credible.lloreggia.ch/ci-cd/): GitHub Actions, GitLab CI, Azure DevOps, Jenkins, TeamCity,
  Bitbucket Pipelines, Docker and Kubernetes
- [Local development](https://credible.lloreggia.ch/local/): .NET, Node.js, Java, Python, Docker Compose
- [Changelog](CHANGELOG.md)

The documentation describes the latest release; its source is in [`docs/`](docs).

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
