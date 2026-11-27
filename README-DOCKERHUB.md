# Credible

[Credible](https://github.com/loreggia/credible) is a secret/password manager server aimed for usage in CI/CD pipelines through its CLI access tool.

# Usage

The server is configured with environment variables, e.g. with PostgreSQL:

```sh
docker run -d -p 8080:8080 \
  -e Credible__Database__Provider=PostgreSql \
  -e ConnectionStrings__Database="Host=db;Database=credible;Username=credible;Password=..." \
  -e Credible__Authentication__Authority=https://credible.example.com \
  -e Credible__Email__FromAddress=credible@example.com \
  -e ConnectionStrings__Smtp="Endpoint=smtp://user:password@smtp.example.com:587" \
  loreggia/credible
```

The server generates the certificates for its tokens and stores them in the database; to use your own, see
[Token certificates](https://github.com/loreggia/credible#token-certificates).

On every start the server writes an admin token to its output (`docker logs`); sign in to the admin UI with any email
address and the token as the password.

See the [README](https://github.com/loreggia/credible#server-configuration) for all settings, running behind a
reverse proxy and the CLI, and [`docker-compose.yml`](https://github.com/loreggia/credible/blob/main/docker/docker-compose.yml)
for an example with PostgreSQL and nginx-proxy.

# Builds

[![CI](https://github.com/loreggia/credible/actions/workflows/ci.yml/badge.svg)](https://github.com/loreggia/credible/actions/workflows/ci.yml)
[![Docker release](https://github.com/loreggia/credible/actions/workflows/docker-release.yml/badge.svg)](https://github.com/loreggia/credible/actions/workflows/docker-release.yml)
