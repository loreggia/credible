# Bitbucket Pipelines

This guide reads secrets in Bitbucket Pipelines with a [client](../concepts/clients). See [Pipelines](./) for creating
the client and the project's `credible.json`.

## Store the client key

Bitbucket variables can't hold line breaks, so put the private key on one line, which the CLI accepts too:

```sh
tr -d '\n' < client-key.pem
```

Add it as a **Secured** repository variable (**Repository settings** → **Pipelines** → **Repository variables**) named
`Credible__Authentication__ClientKey`, and the client ID as `Credible__Authentication__ClientId`. Secured variables are
masked in the log.

With a client per environment, add them as **Deployment variables** of the Bitbucket deployment environment instead:
a step with that `deployment` gets them.

## Pipeline

```yaml
image: atlassian/default-image:4

definitions:
  steps:
    - step: &deploy
        name: Deploy
        script:
          - curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
          - export PATH="$HOME/.local/bin:$PATH"
          - export Credible__Server__Url=https://credible.example.com
          - export CREDIBLE_ENVIRONMENT=$BITBUCKET_DEPLOYMENT_ENVIRONMENT
          - credible run -- ./deploy.sh

pipelines:
  branches:
    main:
      - step:
          <<: *deploy
          deployment: production
```

`run` starts `deploy.sh` with the variables of `credible.json`'s `env`. `$BITBUCKET_DEPLOYMENT_ENVIRONMENT` is the
step's deployment environment, `production` here; set `CREDIBLE_ENVIRONMENT` to a fixed name if Credible's
environments are named differently. The step's image needs `curl` (or `wget`), `tar` and `sha256sum`, and glibc, as
the default image has.

For several commands, put the values in the step's shell instead:

```yaml
script:
  - eval "$(credible export --format shell)"
  - ./migrate.sh
  - ./deploy.sh
```

## Keyless authentication {#keyless}

Instead of storing a key, a step can authenticate with its Bitbucket OIDC id token, see
[Keyless pipelines](../concepts/federation). The repository's **Repository settings** → **Pipelines** → **OpenID
Connect** page shows the workspace's identity provider URL and audience, and in its example payload the repository's
UUID and, for a deployment environment you pick, the environment's UUID.

Add a federated credential to the client (**Clients** → **Federated credentials**, preset Bitbucket Pipelines) with the
workspace, the repository's UUID, and optionally the deployment environment's UUID and a branch. Bitbucket's subject
is `{repository UUID}[:{environment UUID}]:{step UUID}`, with a new step UUID for every run, so the preset trusts any
step of the repository (`{repository UUID}:*`) or of the environment, and limits the branch with a condition on the
`branchName` claim. Then list the credential's audience in the step, the server's issuer by default, and run the CLI
with `--federated bitbucket` and the client's ID:

```yaml
definitions:
  steps:
    - step: &deploy
        name: Deploy
        oidc:
          audiences:
            - https://credible.example.com/ # the credential's audience: the server's issuer by default
        script:
          - curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
          - export PATH="$HOME/.local/bin:$PATH"
          - export Credible__Server__Url=https://credible.example.com
          - export Credible__Authentication__ClientId=3f0c… # the client's ID, not secret
          - export CREDIBLE_FEDERATED=bitbucket
          - export CREDIBLE_ENVIRONMENT=$BITBUCKET_DEPLOYMENT_ENVIRONMENT
          - credible run -- ./deploy.sh
```

The CLI reads the token from `BITBUCKET_STEP_OIDC_TOKEN`. Without `oidc: audiences`, the token's audience is the
workspace's audience from the OpenID Connect page (`ari:cloud:bitbucket::workspace/…`): set that as the credential's
audience instead. The server allows the issuers of all Bitbucket workspaces by default
(`Credible:Authentication:FederatedIssuers:Bitbucket`); each credential names its workspace.

## Files and transforms

`pull` writes the file secrets and runs the transforms of `credible.json`:

```yaml
script:
  - credible pull
  - ./deploy.sh
```

Don't declare the written files as `artifacts`: they're kept with the pipeline and can be downloaded. Read the secrets
in the step that uses them.

## Masking

Bitbucket only masks the values of secured variables, not values a step reads at runtime. So don't print them, don't
use `set -x` in scripts that handle them, and prefer `run` to files.
