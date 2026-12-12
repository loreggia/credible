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
