# Docker Compose

See [Local development](./) for signing in and the project's `credible.json`.

## `run`

Start Compose with `run`, and pass the variables on to the services by name:

```yaml
services:
  web:
    build: .
    environment:
      - ConnectionStrings__Db
      - API_KEY
  db:
    image: postgres:18
    environment:
      - POSTGRES_PASSWORD
```

```sh
credible run -- docker compose up
```

A variable listed without a value takes it from the environment of `docker compose`, which `run` set from
`credible.json`'s `env`. The values reach the containers exactly as they are, including `$`, quotes and line breaks.
Compose can also use them in the file itself, e.g. `image: registry.example.com/web:${WEB_TAG}`.

The values are read when `docker compose up` starts: run it again (e.g. `credible run -- docker compose up -d`) to
recreate the containers with changed values.

## `env_file`

To start Compose without the CLI, e.g. from an IDE, write the values into a file once and use it as the services'
`env_file`:

```sh
credible export --out .env.secrets
```

```yaml
services:
  web:
    build: .
    env_file: .env.secrets
```

Add `.env.secrets` to `.gitignore`, and run the command again when a secret changes:

```sh
echo .env.secrets >> .gitignore
```

`export` single-quotes the values, which Compose passes on as they are, including `$`, `"` and `\`.

::: warning Values with single quotes or line breaks
A value with `'` or a line break can't be single-quoted, so it's written double-quoted. Compose expands variables in
the double-quoted values of an `env_file`, so such a value changes if it also has `$` (`$HOME` becomes your home
directory). Use `run` for such values.
:::

Compose also reads a file named `.env` next to `compose.yaml` for the `${...}` variables in the file itself, but it
doesn't pass them on to the containers by itself; that's what `environment` or `env_file` does.
