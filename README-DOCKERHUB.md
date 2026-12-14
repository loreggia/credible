# Credible

[Credible](https://credible.lloreggia.ch/) is a secret/password manager server aimed for usage in CI/CD pipelines through its CLI access tool.

> **Warning:** Credible is in early development and not ready for production use yet. Don't use it for secrets that
> matter: it hasn't had a security review, and until version 1.0 a new version can change the API, the CLI, the
> configuration and the database without a migration path.

# Usage

The server is configured with environment variables, e.g. with PostgreSQL:

```sh
docker run -d -p 8080:8080 \
  -e Credible__Database__Provider=PostgreSql \
  -e ConnectionStrings__Database="Host=db;Database=credible;Username=credible;Password=..." \
  -e Credible__Authentication__Authority=https://credible.example.com \
  -e ConnectionStrings__Smtp="Endpoint=smtp://smtp.example.com:587;Username=user;Password=password" \
  loreggia/credible
```

The server generates the certificates for its tokens and stores them in the database; to use your own, see
[Token certificates](https://credible.lloreggia.ch/server/token-certificates).

On every start the server writes an admin token to its output (`docker logs`); sign in to the admin UI with any email
address and the token as the password.

See the [documentation](https://credible.lloreggia.ch/server/configuration) for all settings, running
[behind a reverse proxy](https://credible.lloreggia.ch/server/installation#behind-a-reverse-proxy) and the CLI, and [`docker-compose.yml`](https://github.com/loreggia/credible/blob/main/docker/docker-compose.yml)
for an example with PostgreSQL and nginx-proxy.

The CLI that pipelines use to fetch secrets has its own image,
[`loreggia/credible-cli`](https://hub.docker.com/r/loreggia/credible-cli).

# Tags

Each tag has an image for `linux/amd64` and one for `linux/arm64`, and Docker pulls the one for its host. The tags
ending in `-linux-x64` and `-linux-arm64` (e.g. `1.2.3-linux-arm64`) are the image of one platform.

- `1.2.3`: a version; `1.2`, `1` and `latest` point to the newest version of each, see the
  [changelog](https://github.com/loreggia/credible/blob/main/CHANGELOG.md)
- `edge`: the latest build of `main` (each build also has its own tag, e.g. `1.2.4-preview.0.5`)

# Builds

[![Release](https://github.com/loreggia/credible/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/loreggia/credible/actions/workflows/release.yml)
