# GitLab CI

This guide reads secrets in a GitLab CI/CD pipeline with a [client](../concepts/clients). See [Pipelines](./) for
creating the client and the project's `credible.json`.

## Store the client key

Add these CI/CD variables in the project's (or group's) **Settings** → **CI/CD** → **Variables**:

| Key                                   | Type     | Value                                                 |
| ------------------------------------- | -------- | ----------------------------------------------------- |
| `Credible__Authentication__ClientId`  | Variable | The client's ID                                       |
| `Credible__Authentication__ClientKey` | **File** | The client's private key (PEM); mark it **Protected** |

With the type **File**, GitLab writes the key to a temporary file and sets the variable to its path, which the CLI
accepts as well as the PEM text. Protected variables are only passed to pipelines of protected branches and tags. With
a client per environment, set the variables' **Environment scope** to the GitLab environment, e.g. `production`.

## Pipeline

```yaml
variables:
  Credible__Server__Url: https://credible.example.com
  CREDIBLE_VERSION: 1.2.0

deploy:
  stage: deploy
  image: debian:12-slim
  environment: production
  variables:
    CREDIBLE_ENVIRONMENT: production
  before_script:
    - apt-get update && apt-get install -y --no-install-recommends ca-certificates curl
    - curl -fsSL https://credible.lloreggia.ch/install.sh | sh
    - export PATH="$HOME/.local/bin:$PATH"
  script:
    - credible run -- ./deploy.sh
  rules:
    - if: $CI_COMMIT_BRANCH == $CI_DEFAULT_BRANCH
```

`run` starts `deploy.sh` with the variables of `credible.json`'s `env`. The install script reads the version from
`CREDIBLE_VERSION`; the job's image needs `curl` (or `wget`), `tar` and `sha256sum`, and glibc: on Alpine, use the
[CLI image](#cli-image) instead.

For several commands, put the values in the job's shell instead:

```yaml
script:
  - eval "$(credible export --format shell)"
  - ./migrate.sh
  - ./deploy.sh
```

## Keyless authentication {#keyless}

Instead of storing a key, the job can authenticate with a GitLab OIDC id token, see
[Keyless pipelines](../concepts/federation). Add a federated credential to the client (**Clients** → **Federated
credentials**, preset GitLab CI), e.g. for the branch `main` of `acme/web` (subject
`project_path:acme/web:ref_type:branch:ref:main`); protect the branch, since any pipeline on it matches. Then declare
the token in the job with the credential's audience, and run the CLI with `--federated gitlab` and the client's ID:

```yaml
deploy:
  stage: deploy
  image: debian:12-slim
  id_tokens:
    CREDIBLE_ID_TOKEN:
      aud: https://credible.example.com/ # the credential's audience: the server's issuer by default
  variables:
    Credible__Server__Url: https://credible.example.com
    Credible__Authentication__ClientId: 3f0c… # the client's ID, not secret
    CREDIBLE_FEDERATED: gitlab
    CREDIBLE_ENVIRONMENT: production
  before_script:
    - apt-get update && apt-get install -y --no-install-recommends ca-certificates curl
    - curl -fsSL https://credible.lloreggia.ch/install.sh | sh
    - export PATH="$HOME/.local/bin:$PATH"
  script:
    - credible run -- ./deploy.sh
  rules:
    - if: $CI_COMMIT_BRANCH == $CI_DEFAULT_BRANCH
```

The CLI reads the token from `CREDIBLE_ID_TOKEN`; to use another name, set
`Credible__Authentication__FederatedTokenVariable`. GitLab gives the job one token that lives as long as the job's
timeout, and every `credible` command of the job may use it. For a self-managed GitLab, the server must allow its URL as
an issuer (`Credible__Authentication__FederatedIssuers__GitLab=https://gitlab.example.com`, see
[Configuration](../server/configuration#federated-pipelines)).

## Files and transforms

`pull` writes the file secrets and runs the transforms of `credible.json`:

```yaml
script:
  - credible pull
  - ./deploy.sh
```

Keep the written files out of `artifacts` and `cache`: artifacts can be downloaded by anyone who can see the pipeline,
and a `dotenv` report passes its values to later jobs as plain variables. Read the secrets in the job that uses them.

## Masking

GitLab only masks the values of its own masked CI/CD variables, not values a job reads at runtime. So don't print
them, don't use `set -x` in scripts that handle them, and prefer `run` to files.

## CLI image

When a job only needs the CLI, run it in [`loreggia/credible-cli`](../cli/installation#docker) with the entrypoint
reset, since GitLab runs the job's script in the image's shell. E.g. a scheduled pipeline that fails when a value the
client can read expires soon:

```yaml
expiring-secrets:
  image:
    name: loreggia/credible-cli:latest
    entrypoint: [""]
  script:
    - expiring=$(credible search "is:expiring")
    - |
      if [ -n "$expiring" ]; then
        echo "These secrets expire soon or have expired:"
        echo "$expiring"
        exit 1
      fi
  rules:
    - if: $CI_PIPELINE_SOURCE == "schedule"
```

The CLI runs as the user `app` (UID 1654) in the image. Pin a version tag instead of `latest`.
