# Installation

The server hosts the admin UI and the API, and is its own OpenID Connect provider. It runs in Docker or from the
release package, with a SQLite, SQL Server or PostgreSQL database. The database schema is created and migrated on
startup.

## Docker

The image is [`loreggia/credible`](https://hub.docker.com/r/loreggia/credible). Its tags are the versions (`1.2.3`,
and `1.2`, `1` and `latest` for the newest of each), and `edge` for the latest build of `main`; see the
[changelog](https://github.com/loreggia/credible/blob/main/CHANGELOG.md) for the changes of each version. Each tag
has an image for `linux/amd64` and one for `linux/arm64`, and Docker pulls the one for its host.

The server is configured with environment variables (see [Configuration](./configuration)), e.g. with PostgreSQL:

```sh
docker run -d -p 8080:8080 \
  -e Credible__Database__Provider=PostgreSql \
  -e ConnectionStrings__Database="Host=db;Database=credible;Username=credible;Password=..." \
  -e Credible__Authentication__Authority=https://credible.example.com \
  -e ConnectionStrings__Smtp="Endpoint=smtp://smtp.example.com:587;Username=user;Password=password" \
  loreggia/credible
```

[`docker/docker-compose.yml`](https://github.com/loreggia/credible/blob/main/docker/docker-compose.yml) is an example
running the server with a PostgreSQL database behind a reverse proxy.

In the image the server runs as the user `app` (UID 1654), which needs to be able to read mounted files, such as
[certificates](./token-certificates).

## Self-hosted

Download the server package for your platform from the [releases](https://github.com/loreggia/credible/releases)
(`credible-server-linux-x64.zip`, `credible-server-linux-arm64.zip` or `credible-server-win-x64.zip`, each with the
.NET runtime), configure it (see [Configuration](./configuration)) and run `./Credible.Server` from its folder:
`appsettings.json` is read from the current directory.

To move to a new version, see [Upgrading](./upgrading).

## Behind a reverse proxy

Behind a reverse proxy that terminates TLS, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` so that the server uses
the proxy's `X-Forwarded-Proto` and `X-Forwarded-For` headers (by default they're only accepted from localhost), and
`Credible__Http__EnableHttpsRedirection=false` if the proxy already redirects to HTTPS.

Keep the request bodies of `/connect/*` and `/Identity/*` and the `Authorization` header out of the proxy's logs: see
[Transport encryption](./transport-encryption).

### Bot protection

Pipelines call the server from CI runners, which a CDN's bot protection treats as bots: a challenge such as
Cloudflare's "Just a moment..." page can't be solved by the CLI. The CLI then fails with
`Authentication failed: Forbidden` (exit code 11) while the same command works from your machine. To check, request
the token endpoint from a runner: a challenge answers with HTTP 403 and a `cf-mitigated: challenge` header instead of
the server's own error.

```sh
curl -sS -o /dev/null -D - -X POST https://credible.example.com/connect/token
```

Exempt the paths the CLI calls, `/.well-known/*`, `/connect/*` and `/api/*`, from the bot protection, and keep it for
the rest. On Cloudflare that's a WAF custom rule with the Skip action, but only for checks that rules can skip: the
free plan's Bot Fight Mode can't be skipped by any rule, so either turn it off or set the server's DNS record to DNS
only, so Cloudflare doesn't proxy it. The server then needs its own TLS certificate, for example from your reverse
proxy.

## First sign-in

On every start the server writes a new admin token to stdout (`docker logs` in Docker):

```
Token for administrative access (use as password): <token>
```

Sign in to the admin UI with any email address and this token as the password. If there's no user with that address,
it's created without a password, and the user is made an administrator. Set a password under your account's
"Password" page (or use "Forgot your password?"), since the token changes on every restart. Then create the users,
user groups and clients, and give them [permissions on the folders](../concepts/folders-and-permissions).

::: warning
Keep the server's output private: anyone with the token can sign in as an administrator until the server restarts.
:::
