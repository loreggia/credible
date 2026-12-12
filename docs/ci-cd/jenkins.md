# Jenkins

This guide reads secrets in a Jenkins Declarative Pipeline with a [client](../concepts/clients). See [Pipelines](./)
for creating the client and the project's `credible.json`.

## Store the client key

Add two credentials (**Manage Jenkins** → **Credentials**, or in a folder, so that only its jobs can use them):

| Kind        | ID                    | Value                                   |
| ----------- | --------------------- | --------------------------------------- |
| Secret text | `credible-client-id`  | The client's ID                         |
| Secret file | `credible-client-key` | The client's private key, as a PEM file |

`withCredentials` binds a secret file as the path of a temporary copy, which the CLI accepts as well as the PEM text,
and deletes it when the block ends.

## Install the CLI

Install it on the agents once, e.g. to `/usr/local/bin` as root:

```sh
curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0 --dir /usr/local/bin
```

Or in the pipeline, into the workspace (the agent needs `curl` or `wget`, `tar` and `sha256sum`):

```groovy
sh 'curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0 --dir "$WORKSPACE/.credible"'
```

and call it as `"$WORKSPACE/.credible/credible"`. Or use the [Docker agent](#docker-agent).

## Pipeline

```groovy
pipeline {
    agent any

    environment {
        Credible__Server__Url = 'https://credible.example.com'
        CREDIBLE_ENVIRONMENT = 'production'
    }

    stages {
        stage('Deploy') {
            when { branch 'main' }
            steps {
                withCredentials([
                    string(credentialsId: 'credible-client-id', variable: 'Credible__Authentication__ClientId'),
                    file(credentialsId: 'credible-client-key', variable: 'Credible__Authentication__ClientKey')
                ]) {
                    sh 'credible run -- ./deploy.sh'
                }
            }
        }
    }
}
```

`run` starts `deploy.sh` with the variables of `credible.json`'s `env`. Keep the `sh` scripts in single quotes, so
that the shell expands variables instead of Groovy, which would put them into the script's text.

For several commands, put the values in the shell instead:

```groovy
sh '''
    eval "$(credible export --format shell)"
    ./migrate.sh
    ./deploy.sh
'''
```

## Files and transforms

`pull` writes the file secrets and runs the transforms of `credible.json`:

```groovy
sh 'credible pull'
```

Don't archive the written files with `archiveArtifacts` or `stash` them for other agents. Delete them when the job
ends, e.g. with `cleanWs()` (Workspace Cleanup plugin) in a `post { always { ... } }` block, since a workspace stays on
the agent.

## Masking

Jenkins masks the values of the bound credentials (the client ID and the key file's path), not values the CLI reads.
So don't print them, don't use `set -x` in scripts that handle them, and prefer `run` to files.

## Docker agent

With the Docker Pipeline plugin, the steps can run in the [CLI image](../cli/installation#docker). Reset its
entrypoint (`credible`), since Jenkins starts the container with a command of its own and runs the steps in its shell:

```groovy
pipeline {
    agent {
        docker {
            image 'loreggia/credible-cli:latest'
            args '--entrypoint='
        }
    }

    environment {
        Credible__Server__Url = 'https://credible.example.com'
    }

    stages {
        stage('Configuration') {
            steps {
                withCredentials([
                    string(credentialsId: 'credible-client-id', variable: 'Credible__Authentication__ClientId'),
                    file(credentialsId: 'credible-client-key', variable: 'Credible__Authentication__ClientKey')
                ]) {
                    sh 'credible pull'
                }
            }
        }
    }
}
```

Jenkins runs the container as the agent's user and mounts the workspace, so the files land in the workspace. The image
only has the CLI and a shell: for other tools, use a stage-level agent with your own image and the installed CLI. Pin a
version tag instead of `latest`.
