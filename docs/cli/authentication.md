# Authentication

The CLI authenticates either as you, after [`credible login`](#signing-in-as-yourself), or as a
[client](../concepts/clients) with its ID and private key, e.g. [in a pipeline](#in-pipelines). A client's credentials
win over a login.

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

The [pipeline guides](../ci-cd/) show how to store the key and read the secrets in GitHub Actions, GitLab CI, Azure
DevOps, Jenkins, TeamCity, Bitbucket Pipelines, Docker and Kubernetes.

## Tokens

The CLI reuses its access token until shortly before it expires, so a command that makes several requests
authenticates once; with a login, the following commands reuse it too.
