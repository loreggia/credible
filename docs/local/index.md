# Local development

On their own machine, developers read the project's secrets as themselves, with their own permissions, instead of
keeping a copy in a `.env` file or the user secrets that nobody updates. The guides show it for each stack:

- [.NET](./dotnet)
- [Node.js](./node)
- [Java](./java)
- [Python](./python)
- [Docker Compose](./docker-compose)

## 1. Sign in

Sign in once per server, in the browser (see [Authentication](../cli/authentication#signing-in-as-yourself)):

```sh
credible login --server https://credible.example.com --environment development
```

The login is kept until it's unused for 14 days, and `--environment` makes `development` the default environment for
this server, so the commands read its values (see [Environments](../concepts/environments)).

Give developers Read on the project's folders, limited to the `development` environment, so they read the development
values and the defaults, but not the `production` overrides (see
[Folders and permissions](../concepts/folders-and-permissions#limited-to-environments)).

## 2. List the secrets in `credible.json`

Commit a [`credible.json`](../cli/manifest) at the project's root with the variables the app needs:

```json
{
  "server": "https://credible.example.com",
  "env": {
    "ConnectionStrings__Db": "MyApp/Db",
    "API_KEY": "MyApp/ApiKey"
  }
}
```

It holds the secrets' paths, not their values. The CLI finds it in the current directory or its parents, so the
commands work from any folder of the project. With `server` in it, a new developer only runs `credible login` in the
project.

## 3. Run the app

`run` starts the app with the secrets as environment variables, without writing them anywhere:

```sh
credible run -- dotnet run
credible run -- npm run dev
credible run -- ./gradlew bootRun
credible run -- python manage.py runserver
```

It reads the secrets once, when the app starts: restart it to pick up a changed value. When a tool needs a file
instead, [`export`](../cli/manifest#export) writes them as a `.env` file, Java properties, JSON or into the .NET user
secrets.

::: warning Keep written secrets out of git
Add every file `export --out` or `pull` writes (`.env`, `application-local.properties`, ...) to `.gitignore`. `export
--out` makes the file readable only by you on Linux and macOS, but it stays until you delete it.
:::
