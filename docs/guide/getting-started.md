# Get started

This guide runs a Credible server on your computer with Docker, stores a first secret, and reads it with the CLI:
first signed in as yourself, as a developer would, then as a pipeline's client. It takes about ten minutes.

You need [Docker](https://docs.docker.com/get-docker/) and the [.NET SDK](https://dotnet.microsoft.com/download) (only
for its development certificate, see below).

## 1. Run the server

The server signs users and the CLI in over HTTPS only, so it needs a certificate that your browser and the CLI trust.
For a local server the simplest is the ASP.NET Core development certificate for `localhost`: trust it, and export it
for the container.

::: code-group

```sh [Linux, macOS]
dotnet dev-certs https --trust
mkdir -p certs
dotnet dev-certs https -ep certs/localhost.pfx -p changeit
chmod 644 certs/localhost.pfx # the server runs as the user app (UID 1654) in the container
```

```powershell [Windows]
dotnet dev-certs https --trust
dotnet dev-certs https -ep certs\localhost.pfx -p changeit
```

:::

On Linux, `--trust` covers only some browsers and distributions; see
[Trust the HTTPS certificate on Linux](https://learn.microsoft.com/aspnet/core/security/enforcing-ssl#trust-the-aspnet-core-https-development-certificate).

Then start the server on `https://localhost:8443`, with the database (SQLite) in the volume `credible-data`:

::: code-group

```sh [Linux, macOS]
docker run -d --name credible -p 8443:8443 \
  -e ASPNETCORE_HTTPS_PORTS=8443 \
  -e ASPNETCORE_Kestrel__Certificates__Default__Path=/certs/localhost.pfx \
  -e ASPNETCORE_Kestrel__Certificates__Default__Password=changeit \
  -e Credible__Authentication__Authority=https://localhost:8443 \
  -e ConnectionStrings__Database="Data Source=/home/app/credible.db" \
  -v "$PWD/certs:/certs:ro" -v credible-data:/home/app \
  loreggia/credible
```

```powershell [Windows]
docker run -d --name credible -p 8443:8443 `
  -e ASPNETCORE_HTTPS_PORTS=8443 `
  -e ASPNETCORE_Kestrel__Certificates__Default__Path=/certs/localhost.pfx `
  -e ASPNETCORE_Kestrel__Certificates__Default__Password=changeit `
  -e Credible__Authentication__Authority=https://localhost:8443 `
  -e "ConnectionStrings__Database=Data Source=/home/app/credible.db" `
  -v "${PWD}\certs:/certs:ro" -v credible-data:/home/app `
  loreggia/credible
```

:::

This is a setup to try Credible out: the secrets are stored unencrypted, and the server has no mail. For a real
server, configure a database, a key that encrypts the secrets, and mail; see the
[server configuration](https://github.com/loreggia/credible#server-configuration).

## 2. Sign in

On every start the server writes a new admin token to its output:

```sh
docker logs credible 2>&1 | grep "Token for administrative access"
```

Open [https://localhost:8443](https://localhost:8443) and sign in with any email address and the token as the
password. The first time, this creates your user and makes it an administrator. The token changes on every restart, so
set a password for your user on its **Password** page (open the account menu in the header, then **Manage account**).

Anyone who can read the server's output can sign in as an administrator until it restarts, so keep it private.

## 3. Create a folder, a secret and an environment

1. On the **Environments** page, create an environment named `development`.
2. On the **Secrets** page, choose **Create Folder** and name it `Demo`.
3. In the folder, choose **Create Secret**: name it `Greeting` and give it the value `Hello from Credible`.
4. Edit the secret again and choose **Add Override**: pick `development` and give it the value
   `Hello from development`.

The secret's path is `Demo/Greeting`. Without an environment the CLI reads its default value; with
`--environment development` it reads the override.

## 4. Install the CLI

::: code-group

```sh [Linux, macOS]
curl -fsSL https://credible.lloreggia.ch/install.sh | sh
```

```powershell [Windows]
irm https://credible.lloreggia.ch/install.ps1 | iex
```

:::

The script downloads the latest release for your platform, checks it against the release's checksums and puts
`credible` in `~/.local/bin` (Linux, macOS) or `%LOCALAPPDATA%\Programs\credible` (Windows). Open a new terminal if the
directory wasn't on your `PATH` yet, then check it with `credible --version`.

## 5. Sign in with the CLI and run a command

```sh
credible login --server https://localhost:8443
```

The browser opens to sign in, asks whether the Credible CLI may use Credible as you, and hands the login back to the
CLI. The login is kept for this server, so the next commands just work:

::: code-group

```sh [Linux, macOS]
credible run --env GREETING=Demo/Greeting -- sh -c 'echo "$GREETING"'
# Hello from Credible

credible run --environment development --env GREETING=Demo/Greeting -- sh -c 'echo "$GREETING"'
# Hello from development
```

```powershell [Windows]
credible run --env GREETING=Demo/Greeting -- pwsh -c '$env:GREETING'
# Hello from Credible

credible run --environment development --env GREETING=Demo/Greeting -- pwsh -c '$env:GREETING'
# Hello from development
```

:::

`run` starts the command with the secrets as environment variables, and exits with its exit code. Instead of passing
them with `--env`, a project lists the secrets it needs in a `credible.json` at its root, which is meant to be
committed: it holds the secrets' paths, not their values.

```json
{
  "server": "https://localhost:8443",
  "environment": "development",
  "env": { "GREETING": "Demo/Greeting" }
}
```

With it, `credible run -- npm start` (or `dotnet run`, `./gradlew bootRun`, …) runs your app with its secrets.

## 6. Read the secret in a pipeline

A pipeline signs in as a **client** instead of as a user, with a key pair:

1. On the **Clients** page, choose **Create Client** and name it `demo-pipeline`. Credible generates a key pair and
   shows the private key once: save it as `client-key.pem`. Note the client's **Client ID**.
2. On the **Secrets** page, edit the `Demo` folder and give `demo-pipeline` the **Read** permission.

A CI system keeps the client ID and the private key as secrets, and passes them to the CLI as environment variables:

```sh
export Credible__Server__Url=https://localhost:8443
export Credible__Authentication__ClientId=<the client ID>
export Credible__Authentication__ClientKey="$(cat client-key.pem)"

credible export --env GREETING=Demo/Greeting
# GREETING="Hello from Credible"
```

`export` writes the secrets as a `.env` file, as shell statements or as JSON, or hands them to the CI system as masked
variables, e.g. `--format github` on GitHub Actions. The client's credentials win over your own login, so unset them
to go back to it.

## Clean up

```sh
docker rm -f credible
docker volume rm credible-data
credible logout --server https://localhost:8443
```

## Next steps

- Run the server for real: [installation](../server/installation), [configuration](../server/configuration) and
  [encryption](../server/encryption).
- Learn how [folders and permissions](../concepts/folders-and-permissions), [environments](../concepts/environments)
  and [transforms](../concepts/transforms) work.
- Put a project's secrets in a [`credible.json`](../cli/manifest), and read them
  [in your pipelines](../ci-cd/): GitHub Actions, GitLab CI, Azure DevOps, Jenkins, TeamCity, Bitbucket Pipelines,
  Docker and Kubernetes.
- Use it for [local development](../local/) with .NET, Node.js, Java, Python or Docker Compose.
