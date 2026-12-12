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
