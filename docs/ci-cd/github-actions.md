# GitHub Actions

This guide reads secrets in a GitHub Actions workflow with a [client](../concepts/clients). See
[Pipelines](./) for creating the client and the project's `credible.json`.

## Store the client key

Add the client's private key as a secret of the repository or of a deployment environment (**Settings** → **Secrets
and variables** → **Actions**), e.g. `CREDIBLE_CLIENT_KEY`, with the whole PEM text including the `BEGIN` and `END`
lines. The client ID isn't secret: a variable such as `CREDIBLE_CLIENT_ID` will do.

With a client per environment, store each one's key as a secret of the GitHub environment of the same name: a job
then only gets the key of its `environment`, after the environment's protection rules (e.g. required reviewers).

## Workflow

```yaml
name: Deploy

on:
  push:
    branches: [main]

jobs:
  deploy:
    runs-on: ubuntu-latest
    environment: production
    env:
      Credible__Server__Url: https://credible.example.com
      CREDIBLE_ENVIRONMENT: production
    steps:
      - uses: actions/checkout@v7

      - name: Install the Credible CLI
        run: curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0

      - name: Get secrets
        env:
          Credible__Authentication__ClientId: ${{ vars.CREDIBLE_CLIENT_ID }}
          Credible__Authentication__ClientKey: ${{ secrets.CREDIBLE_CLIENT_KEY }}
        run: credible export --format github

      - name: Deploy
        run: ./deploy.sh # the variables of credible.json's env are set, and masked in the log
```

The install script adds `~/.local/bin` to the `PATH` of the following steps. `export --format github` masks every
value in the job log (`::add-mask::`) and adds the variables to `$GITHUB_ENV`, so the following steps of the job have
them. The key is only passed to the step that needs it.

On a Windows runner, install the CLI with PowerShell; the rest is the same:

```yaml
- name: Install the Credible CLI
  shell: pwsh
  run: "& ([scriptblock]::Create((irm https://credible.lloreggia.ch/install.ps1))) -Version 1.2.0"
```

## Keyless authentication {#keyless}

Instead of storing a key, the job can authenticate with its GitHub OIDC id token, see
[Keyless pipelines](../concepts/federation). Add a federated credential to the client (**Clients** → **Federated
credentials**, preset GitHub Actions), e.g. for the branch `main` of `acme/web` (subject
`repo:acme/web:ref:refs/heads/main`) or for the environment `production` (`repo:acme/web:environment:production`; a
job with an `environment` has the environment's subject, not the branch's).

Repositories created after 15 July 2026, renamed or transferred since, or opted in to immutable subjects (in the
organization's or repository's OIDC settings) have the owner's and the repository's IDs in the subject:
`repo:acme@123456/web@456789:ref:refs/heads/main`. For those, also fill in the preset's **Owner ID** and **Repository
ID**, e.g. from `gh api repos/acme/web --jq '.owner.id, .id'`; they don't change when the owner or repository is
renamed. If you're unsure which format a repository has, the
[actions-oidc-debugger](https://github.com/github/actions-oidc-debugger) action prints a job's claims.

Then give the job `id-token: write` and run the CLI with `--federated github` and the client's ID, without a key:

```yaml
jobs:
  deploy:
    runs-on: ubuntu-latest
    environment: production
    permissions:
      id-token: write # to request the id token
      contents: read # for actions/checkout
    env:
      Credible__Server__Url: https://credible.example.com
      Credible__Authentication__ClientId: ${{ vars.CREDIBLE_CLIENT_ID }}
      CREDIBLE_FEDERATED: github
      CREDIBLE_ENVIRONMENT: production
    steps:
      - uses: actions/checkout@v7
      - run: curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
      - run: credible export --format github
      - run: ./deploy.sh
```

The CLI requests the token for the server's issuer (e.g. `https://credible.example.com/`), the credential's default
audience; `--federated-audience` (`CREDIBLE_FEDERATED_AUDIENCE`) asks for another one. Without `id-token: write`,
GitHub gives the job no token and the CLI says so. Pull requests from forks get no token either.

## Other ways to read secrets

Run a single step with the secrets, without putting them in the job's environment:

```yaml
- name: Deploy
  env:
    Credible__Authentication__ClientId: ${{ vars.CREDIBLE_CLIENT_ID }}
    Credible__Authentication__ClientKey: ${{ secrets.CREDIBLE_CLIENT_KEY }}
  run: credible run -- ./deploy.sh
```

`run` doesn't register the values for masking: if `deploy.sh` prints one, it shows in the log. Use `export --format
github` when that may happen.

Read a single secret without a `credible.json`:

```yaml
- name: Get the database password
  env:
    Credible__Authentication__ClientId: ${{ vars.CREDIBLE_CLIENT_ID }}
    Credible__Authentication__ClientKey: ${{ secrets.CREDIBLE_CLIENT_KEY }}
  run: credible secret get --secret Apps/Web/DbPassword --format github --variable DB_PASSWORD
```

## Files and transforms

`pull` writes the file secrets and runs the transforms of `credible.json`, e.g. after `dotnet publish`:

```yaml
- name: Write the configuration
  env:
    Credible__Authentication__ClientId: ${{ vars.CREDIBLE_CLIENT_ID }}
    Credible__Authentication__ClientKey: ${{ secrets.CREDIBLE_CLIENT_KEY }}
  run: credible pull
```

Or run one transform without a `credible.json`:

```yaml
- run: credible transform -t Apps/Web/appsettings -f ./publish/appsettings.json
```

Don't upload the written files with `actions/upload-artifact`: artifacts can be downloaded by anyone with read access
to the repository. On a self-hosted runner, delete them at the end of the job.

## Checking for expiring secrets

A scheduled workflow can fail when a value the client can read expires soon, see [Search](../concepts/search):

```yaml
on:
  schedule:
    - cron: "0 6 * * 1"

jobs:
  expiring:
    runs-on: ubuntu-latest
    env:
      Credible__Server__Url: https://credible.example.com
      Credible__Authentication__ClientId: ${{ vars.CREDIBLE_CLIENT_ID }}
      Credible__Authentication__ClientKey: ${{ secrets.CREDIBLE_CLIENT_KEY }}
    steps:
      - run: curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
      - run: |
          expiring=$(credible search "is:expiring")
          if [ -n "$expiring" ]; then
            echo "$expiring"
            echo "::error::Secrets expire soon or have expired"
            exit 1
          fi
```
