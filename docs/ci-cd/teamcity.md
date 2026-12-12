# TeamCity

This guide reads secrets in a TeamCity build with a [client](../concepts/clients), configured in the UI or with the
Kotlin DSL. See [Pipelines](./) for creating the client and the project's `credible.json`.

## Store the client key

TeamCity parameters starting with `env.` are environment variables of the build steps. Add these to the project or
build configuration (**Parameters** → **Add new parameter**):

| Name                                      | Type     | Value                                            |
| ----------------------------------------- | -------- | ------------------------------------------------ |
| `env.Credible__Server__Url`               | Text     | The server, e.g. `https://credible.example.com`  |
| `env.Credible__Authentication__ClientId`  | Text     | The client's ID                                  |
| `env.Credible__Authentication__ClientKey` | Password | The client's private key on one line (see below) |
| `env.CREDIBLE_ENVIRONMENT`                | Text     | The environment, e.g. `production`               |

A password parameter holds a single line, so put the key on one line, which the CLI accepts too:

```sh
tr -d '\n' < client-key.pem
```

## Read the secrets

The `teamcity` format sets an `env.` parameter for each value with a service message
(`##teamcity[setParameter name='env.NAME' value='...']`), so the following build steps have the values as environment
variables.

::: warning Values are only masked as password parameters
TeamCity masks a value in the build log only if its parameter is defined as a password parameter. So define one for
each variable the build reads, with an empty value and hidden from the run dialog, e.g. `env.DB_PASSWORD`; the
`teamcity` format then fills it.
:::

In the UI, add a **Command Line** step before the steps that need the secrets:

```sh
curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
~/.local/bin/credible export --format teamcity
```

and for each variable of `credible.json`'s `env` a password parameter with an empty value and **Display: Hidden**.

## Kotlin DSL

```kotlin
import jetbrains.buildServer.configs.kotlin.*
import jetbrains.buildServer.configs.kotlin.buildSteps.script

object Deploy : BuildType({
    name = "Deploy"

    vcs {
        root(DslContext.settingsRoot)
    }

    params {
        param("env.Credible__Server__Url", "https://credible.example.com")
        param("env.Credible__Authentication__ClientId", "my-pipeline")
        password("env.Credible__Authentication__ClientKey", "credentialsJSON:<token of the stored key>")
        param("env.CREDIBLE_ENVIRONMENT", "production")
        // filled by `credible export --format teamcity`, masked because they're password parameters
        password("env.DB_PASSWORD", "", display = ParameterDisplay.HIDDEN)
        password("env.API_KEY", "", display = ParameterDisplay.HIDDEN)
    }

    steps {
        script {
            name = "Get secrets"
            scriptContent = """
                curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0
                ~/.local/bin/credible export --format teamcity
            """.trimIndent()
        }
        script {
            name = "Deploy"
            scriptContent = "./deploy.sh"
        }
    }
})
```

Don't put the key itself in the DSL: store it as a secure value in the project's **Versioned Settings** → **Tokens**
and reference it as `credentialsJSON:<token>`.

## Other ways to read secrets

Run one step with the secrets as environment variables, without build parameters:

```sh
~/.local/bin/credible run -- ./deploy.sh
```

TeamCity doesn't know these values, so they aren't masked if `deploy.sh` prints one.

Read a single secret into a parameter:

```sh
~/.local/bin/credible secret get --secret Apps/Web/DbPassword --format teamcity --variable DB_PASSWORD
```

## Files and transforms

`pull` writes the file secrets and runs the transforms of `credible.json`:

```sh
~/.local/bin/credible pull
```

Don't publish the written files as artifacts, and clean the checkout directory when the build ends (e.g. the **Swabra**
build feature), since it stays on the agent.
