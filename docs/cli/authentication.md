# Authentication

The CLI authenticates either as you, after [`credible login`](#signing-in-as-yourself), or as a
[client](../concepts/clients) with its ID and private key or, without a key, with the CI job's id token
([keyless](#keyless)), e.g. [in a pipeline](#in-pipelines). The CLI
uses the first of these it has:

1. the client's key (`--client-key`), with `--client-id`;
2. the CI job's id token (`--federated`), with `--client-id`;
3. your login.

`test-connection` checks the server URL and the credentials; `whoami` shows the server, the user or client the CLI
authenticates as, the environment and when the access token expires.

## Signing in as yourself

On a developer's machine, sign in as yourself, with your own permissions:

```sh
credible login --server https://credible.example.com
```

`login` opens the browser to sign in (the first time it asks whether the Credible CLI may use Credible as you), and
the browser comes back to the CLI on a port of `127.0.0.1`; with `--no-browser` it only shows the URL, to open in
another browser on the same computer. Without a browser (over SSH, in a container) or with `--device`, it shows a URL
and a code to enter on another device instead.

The login is kept per server, so the following commands just work, e.g. `credible run -- dotnet run`, until it's
revoked or unused for 14 days. `logout` revokes it on the server and deletes it.

The server becomes the [profile](./configuration#profiles)'s, and `--environment` with `login` its default
environment.

## In pipelines

In pipelines the CLI authenticates as a [client](../concepts/clients) created in the admin UI, with its credentials as
options or environment variables, e.g. from pipeline secrets:

| Option         | Environment variable                  |
| -------------- | ------------------------------------- |
| `--client-id`  | `Credible__Authentication__ClientId`  |
| `--client-key` | `Credible__Authentication__ClientKey` |

`--client-key` takes the private key's PEM text or the path of a PEM file.

### Keyless in GitHub Actions, GitLab CI, Azure Pipelines, Bitbucket Pipelines and TeamCity {#keyless}

With a federated credential on the client (see [Keyless pipelines](../concepts/federation)), the CLI authenticates
with the job's OIDC id token instead of a key. Pass the client's ID and the CI system:

| Option                                                         | Environment variable                                                             |
| -------------------------------------------------------------- | -------------------------------------------------------------------------------- |
| `--federated github\|gitlab\|azure\|bitbucket\|teamcity\|auto` | `Credible__Authentication__Federated` or `CREDIBLE_FEDERATED`                    |
| `--federated-audience`                                         | `Credible__Authentication__FederatedAudience` or `CREDIBLE_FEDERATED_AUDIENCE`   |
| `--federated-service-connection`                               | `Credible__Authentication__FederatedServiceConnection`                           |
|                                                                | `Credible__Authentication__FederatedTokenVariable` (default `CREDIBLE_ID_TOKEN`) |

- **github** requests the token from GitHub (the job needs `permissions: id-token: write`), for the audience
  `--federated-audience`, by default the server's issuer (e.g. `https://credible.example.com/`).
- **gitlab** reads the token from the variable `CREDIBLE_ID_TOKEN` (or `FederatedTokenVariable`), which the job
  declares under `id_tokens` with its audience.
- **azure** requests the token for the service connection `--federated-service-connection` (its ID), with the job's
  access token in `SYSTEM_ACCESSTOKEN`; the audience is always `api://AzureADTokenExchange`.
- **bitbucket** reads the step's token from `BITBUCKET_STEP_OIDC_TOKEN`; the step lists the credential's audience under
  `oidc: audiences` in `bitbucket-pipelines.yml`.
- **teamcity** reads the build's token from `TEAMCITY_BUILD_OIDC_TOKEN`, which the build feature **OIDC Token (in build
  parameters)** of JetBrains' OIDC JWT plugin sets (its default parameter `env.TEAMCITY_BUILD_OIDC_TOKEN`), with the
  credential's audience set in the feature.
- **auto** picks the CI system the CLI runs in (`GITHUB_ACTIONS`, `GITLAB_CI`, `TF_BUILD`, `BITBUCKET_BUILD_NUMBER` or `TEAMCITY_VERSION`), and is ignored
  outside them, e.g. on a developer's machine.

A client key, when there is one, wins. The [pipeline guides](../ci-cd/github-actions#keyless) show the whole setup.

The [pipeline guides](../ci-cd/) show how to store the key and read the secrets in GitHub Actions, GitLab CI, Azure
DevOps, Jenkins, TeamCity, Bitbucket Pipelines, Docker and Kubernetes.

## Tokens

The CLI reuses its access token until shortly before it expires, so a command that makes several requests
authenticates once; with a login, the following commands reuse it too.
