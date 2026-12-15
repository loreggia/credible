# Azure DevOps

This guide reads secrets in an Azure Pipelines YAML pipeline with a [client](../concepts/clients). See
[Pipelines](./) for creating the client and the project's `credible.json`.

## Store the client key

Upload the client's private key as a secure file (**Pipelines** → **Library** → **Secure files**), e.g.
`client-key.pem`, and allow the pipeline to use it. Put the client ID in a variable, e.g. `CredibleClientId` in a
variable group or in the pipeline's variables; it isn't secret.

The key could also be a secret variable, but secret variables aren't passed to scripts as environment variables by
themselves: map them with `env`, as below for the secure file's path.

## Pipeline

```yaml
trigger:
  - main

pool:
  vmImage: ubuntu-latest

variables:
  Credible__Server__Url: https://credible.example.com
  CREDIBLE_ENVIRONMENT: production

steps:
  - task: DownloadSecureFile@1
    name: clientKey
    inputs:
      secureFile: client-key.pem

  - script: curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
    displayName: Install the Credible CLI

  - script: credible export --format azure
    displayName: Get secrets
    env:
      Credible__Authentication__ClientId: $(CredibleClientId)
      Credible__Authentication__ClientKey: $(clientKey.secureFilePath)

  - script: ./deploy.sh
    displayName: Deploy
    env:
      DB_PASSWORD: $(DB_PASSWORD)
```

Pipeline variables are passed to scripts as environment variables (`Credible__Server__Url` keeps its name, since it has
no dots). The install script adds `~/.local/bin` to the `PATH` of the following steps (`##vso[task.prependpath]`).

`export --format azure` sets a secret pipeline variable for each variable of `credible.json`'s `env`
(`##vso[task.setvariable ...;issecret=true]`). Azure DevOps masks them in the log, and like every secret variable they
reach a later script only through `env`, as `DB_PASSWORD` above.

On a Windows agent, install the CLI with PowerShell; the rest is the same:

```yaml
- pwsh: "& ([scriptblock]::Create((irm https://credible.lloreggia.ch/install.ps1))) -Version 1.2.0"
  displayName: Install the Credible CLI
```

## Keyless authentication {#keyless}

Instead of storing a key, the pipeline can authenticate with an id token of Azure DevOps, see
[Keyless pipelines](../concepts/federation). Azure DevOps issues one only for a service connection with workload
identity federation:

1. Create an **Azure Resource Manager** service connection with **Workload identity federation**, e.g. `credible`
   (Credible doesn't need the Azure side, so scope it to an empty resource group; read the warning in
   [Keyless pipelines](../concepts/federation#keeping-the-scope-narrow)), and allow the pipeline to use it (the
   connection's **Security** → **Pipeline permissions**).
2. Open the connection (**Project settings** → **Service connections**). Its **Workload Identity federation details**
   show the **Issuer** and the **Subject identifier**; its ID is shown under its name.
   - Newer connections have the issuer of your Entra ID tenant,
     `https://login.microsoftonline.com/{tenant ID}/v2.0`, and a subject identifier like
     `/eid1/c/pub/t/…/a/…/sc/{organization ID}/{connection ID}`. The server must allow your tenant's issuer, e.g.
     `Credible__Authentication__FederatedIssuers__AzureEntra=https://login.microsoftonline.com/{tenant ID}/v2.0` (see
     [Configuration](../server/configuration#federated-pipelines)).
   - Older connections have the issuer `https://vstoken.dev.azure.com/{organization ID}`, which the server allows by
     default, and the subject identifier `sc://{organization}/{project}/{connection}`. Microsoft retires this issuer on
     1 July 2027: convert such connections to the Entra issuer before then, and update the credential.
3. Add a federated credential to the client (**Clients** → **Federated credentials**, preset Azure Pipelines) with the
   issuer and the subject identifier as the connection shows them.

Then run the CLI with `--federated azure`, the client's ID and the connection's ID, and pass it the job's access token.
Azure Pipelines issues a token only for a service connection that a task of the stage names, so name it in a task that
isn't run:

```yaml
variables:
  Credible__Server__Url: https://credible.example.com
  CREDIBLE_ENVIRONMENT: production

steps:
  # never runs: it only names the connection, which Azure Pipelines requires to issue its token
  - task: AzureCLI@2
    displayName: Reference the service connection
    condition: false
    inputs:
      azureSubscription: credible # the service connection's name
      scriptType: bash
      scriptLocation: inlineScript
      inlineScript: "true"

  - script: curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
    displayName: Install the Credible CLI

  - script: credible export --format azure
    displayName: Get secrets
    env:
      Credible__Authentication__ClientId: $(CredibleClientId)
      Credible__Authentication__FederatedServiceConnection: 2c1a… # the service connection's ID
      CREDIBLE_FEDERATED: azure
      SYSTEM_ACCESSTOKEN: $(System.AccessToken) # to request the id token
```

The CLI requests the token from `SYSTEM_OIDCREQUESTURI`, which Azure Pipelines sets, with `SYSTEM_ACCESSTOKEN`, which
it only passes on when it's mapped like above. Without the task that names the connection, Azure Pipelines refuses the
request: "There is no explicit reference to service connection … from current stage". A task that uses the connection
anyway, such as an `AzureCLI@2` step that deploys, is enough on its own.

The token's audience is always `api://AzureADTokenExchange`. Tokens from an Entra ID tenant carry that application's
ID instead, `fb60f99c-7a34-4190-8149-302f77469936`; the preset sets the matching one for the issuer. They're valid for
24 hours and 5 minutes, which the server's `FederatedTokenMaxLifetime` (24 hours, with 10 minutes' tolerance) allows.

## Other ways to read secrets

Run one step with the secrets as environment variables, without pipeline variables:

```yaml
- script: credible run -- ./deploy.sh
  displayName: Deploy
  env:
    Credible__Authentication__ClientId: $(CredibleClientId)
    Credible__Authentication__ClientKey: $(clientKey.secureFilePath)
```

Azure DevOps doesn't know these values, so they aren't masked if `deploy.sh` prints one. Use `export --format azure`
when that may happen.

Read a single secret without a `credible.json`:

```yaml
- script: credible secret get --secret Apps/Web/DbPassword --format azure --variable DB_PASSWORD
  env:
    Credible__Authentication__ClientId: $(CredibleClientId)
    Credible__Authentication__ClientKey: $(clientKey.secureFilePath)
```

## Files and transforms

`pull` writes the file secrets and runs the transforms of `credible.json`, e.g. after building:

```yaml
- script: credible pull
  displayName: Write the configuration
  env:
    Credible__Authentication__ClientId: $(CredibleClientId)
    Credible__Authentication__ClientKey: $(clientKey.secureFilePath)
```

Don't publish the written files as pipeline artifacts, which anyone who can see the pipeline can download. On
self-hosted agents, clean the workspace when the job ends (`workspace: clean: all`).

## Environments

With a client per environment, keep each one's key in its own secure file and use it in the deployment job of the
Azure DevOps environment, whose approvals and checks then guard the key:

```yaml
jobs:
  - deployment: deploy
    environment: production
    strategy:
      runOnce:
        deploy:
          steps:
            - checkout: self
            - task: DownloadSecureFile@1
              name: clientKey
              inputs:
                secureFile: client-key-production.pem
            # ... the steps above
```
