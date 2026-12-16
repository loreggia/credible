# Pipelines

In a pipeline the CLI authenticates as a [client](../concepts/clients) and reads the secrets its
[folder permissions](../concepts/folders-and-permissions) allow. Every guide follows the same steps, with each CI
system's own way of storing the key and passing values on:

- [GitHub Actions](./github-actions)
- [GitLab CI](./gitlab)
- [Azure DevOps](./azure-devops)
- [Jenkins](./jenkins)
- [TeamCity](./teamcity)
- [Bitbucket Pipelines](./bitbucket)
- [Docker and Kubernetes](./docker-kubernetes)

GitHub Actions, GitLab CI, Azure Pipelines, Bitbucket Pipelines and TeamCity (with JetBrains' OIDC JWT plugin) can also
authenticate without a stored key, with the job's OIDC id token:
see [Keyless pipelines](../concepts/federation). The other CI systems use the client's key.

The runners must reach the server: if it's behind a CDN with bot protection, see
[Bot protection](../server/installation#bot-protection).

## 1. Create a client

Create a client for each pipeline (or each pipeline and environment) on the admin UI's **Clients** page. Creating it
shows its private key once: store it as a secret of the CI system right away (see the guide). To keep the key out of
Credible, create the key pair yourself and paste only the public key, see [Clients](../concepts/clients#keys).

Then give the client Read on the folders it needs, and [limit the permission](../concepts/folders-and-permissions#limited-to-environments)
to the environment it deploys, so that e.g. a staging pipeline can't read the `production` values.

## 2. Configure the CLI

The CLI reads its settings from environment variables, so a pipeline sets these:

| Environment variable                  | Value                                                                                      |
| ------------------------------------- | ------------------------------------------------------------------------------------------ |
| `Credible__Server__Url`               | The server, e.g. `https://credible.example.com`; or `server` in `credible.json`            |
| `Credible__Authentication__ClientId`  | The client's ID; it isn't secret                                                           |
| `Credible__Authentication__ClientKey` | The private key as PEM text, or the path of a PEM file                                     |
| `CREDIBLE_ENVIRONMENT`                | The [environment](../concepts/environments) to read, e.g. `production`; or `--environment` |

The key can also be on one line (`tr -d '\n' < client-key.pem`), for CI systems whose secret variables can't hold line
breaks.

## 3. Install the CLI

Most guides use the install script, which needs `curl` (or `wget`), `tar` and `sha256sum` (or `shasum`) on a Linux or
macOS agent, and PowerShell on Windows:

```sh
curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
```

Pin the version (`--version`, or `CREDIBLE_VERSION`), so that a new release doesn't change a pipeline unannounced. The
script puts `credible` in `~/.local/bin`, which it adds to the `PATH` of the next steps on GitHub Actions and Azure
DevOps; elsewhere, add it yourself or install to another directory with `--dir`. On CI systems that run jobs in a
container, the image [`loreggia/credible-cli`](../cli/installation#docker) has the CLI instead. See
[Installation](../cli/installation).

## 4. Read the secrets

List the secrets the project needs in a [`credible.json`](../cli/manifest) next to the code, so that every pipeline
and every developer uses the same names:

```json
{
  "env": { "DB_PASSWORD": "Apps/Web/DbPassword", "API_KEY": "Apps/Web/ApiKey" },
  "files": [{ "secret": "Apps/Web/cert.pfx", "path": "certs/app.pfx" }],
  "transforms": [{ "transform": "Apps/Web/appsettings", "file": "publish/appsettings.json" }]
}
```

Then, depending on what the step needs:

- `credible run -- ./deploy.sh` starts the command with the secrets as environment variables. The values never touch
  the disk or the log, unless the command writes them there, so this is the safest choice on every CI system.
- `credible export --format <format>` hands them to the CI system as masked variables for the next steps (`github`,
  `azure`, `teamcity`), or writes them as `dotenv`, `shell`, `json` or `properties`.
- `credible pull` writes the file secrets and runs the transforms, e.g. before packaging or deploying.
- `credible secret get --secret <path>` reads a single value, e.g. in a script.

The commands fail with an [exit code](../cli/exit-codes) if a secret can't be read, so the pipeline stops.

## Keeping the values out of the log

Only GitHub Actions, Azure DevOps and TeamCity can mask a value that a step creates: use the `github`, `azure` or
`teamcity` format there. Elsewhere only the CI system's own secret variables are masked, so don't print the values,
don't run the scripts with `set -x`, and prefer `run` to files and variables. Files written by `pull` or `export --out`
stay on the agent until the workspace is cleaned: on persistent agents, delete them when the job ends.

Don't pass secrets on to later jobs as artifacts or caches: they can be downloaded by anyone who can see the pipeline.
Read them again in the job that uses them.
