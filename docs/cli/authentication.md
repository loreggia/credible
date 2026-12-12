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

GitHub Actions, with the client's credentials in repository secrets:

```yaml
- name: Install the Credible CLI
  run: curl -fsSL https://credible.lloreggia.ch/install.sh | sh
- name: Get secrets
  env:
    Credible__Server__Url: https://credible.example.com
    Credible__Authentication__ClientId: ${{ secrets.CREDIBLE_CLIENT_ID }}
    Credible__Authentication__ClientKey: ${{ secrets.CREDIBLE_CLIENT_KEY }} # the private key's PEM
  run: |
    credible secret get --secret Apps/Web/DbPassword --format github --variable DB_PASSWORD
    credible transform -t Apps/Web/appsettings -f ./publish/appsettings.json
- name: Deploy
  run: ./deploy.sh # DB_PASSWORD is set, and masked in the log
```

Azure DevOps, with the client ID in a pipeline variable and the private key as a secure file (`client-key.pem`), whose
path is passed:

```yaml
- task: DownloadSecureFile@1
  name: clientKey
  inputs:
    secureFile: client-key.pem
- script: curl -fsSL https://credible.lloreggia.ch/install.sh | sh
  displayName: Install the Credible CLI
- script: credible secret get --secret Apps/Web/DbPassword --format azure --variable DbPassword
  displayName: Get secrets
  env:
    Credible__Server__Url: https://credible.example.com
    Credible__Authentication__ClientId: $(CredibleClientId)
    Credible__Authentication__ClientKey: $(clientKey.secureFilePath)
- script: ./deploy.sh
  env:
    DB_PASSWORD: $(DbPassword)
```

## Tokens

The CLI reuses its access token until shortly before it expires, so a command that makes several requests
authenticates once; with a login, the following commands reuse it too.
