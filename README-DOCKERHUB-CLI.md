# Credible CLI

The command line tool of [Credible](https://credible.lloreggia.ch/), a secret/password manager server aimed for
usage in CI/CD pipelines. The server's image is [`loreggia/credible`](https://hub.docker.com/r/loreggia/credible).

> **Warning:** Credible is in early development and not ready for production use yet. Don't use it for secrets that
> matter: it hasn't had a security review, and until version 1.0 a new version can change the API, the CLI, the
> configuration and the database without a migration path.

# Usage

The entrypoint is `credible`, so the arguments are the CLI's. The server and the client's credentials come from
environment variables:

```sh
docker run --rm \
  -e Credible__Server__Url=https://credible.example.com \
  -e Credible__Authentication__ClientId=my-pipeline \
  -e Credible__Authentication__ClientKey="$(cat client-key.pem)" \
  loreggia/credible-cli secret get --secret Apps/Web/DbPassword
```

Files are written to the working directory `/work`; mount a directory there to keep them, e.g.
`-v "$PWD:/work"`. The CLI runs as the non-root user `app` (UID 1654), which needs to be able to write to it.

The image has a shell, so CI systems that run their scripts inside the job's image can use it (GitLab CI, Jenkins
Docker agents, the TeamCity Docker wrapper); reset the entrypoint there, e.g. in GitLab CI:

```yaml
get-secrets:
  image:
    name: loreggia/credible-cli
    entrypoint: [""]
  script:
    - credible secret get --secret Apps/Web/DbPassword --format dotenv --variable DB_PASSWORD >> deploy.env
```

See the [documentation](https://credible.lloreggia.ch/cli/commands) for the commands and their options.

# Tags

- `1.2.3`: a version; `1.2`, `1` and `latest` point to the newest version of each, see the
  [changelog](https://github.com/loreggia/credible/blob/main/CHANGELOG.md)
- `edge`: the latest build of `main` (each build also has its own tag, e.g. `1.2.4-preview.0.5`)

Each tag is for `linux/amd64` and `linux/arm64`.

# Builds

[![Release](https://github.com/loreggia/credible/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/loreggia/credible/actions/workflows/release.yml)
