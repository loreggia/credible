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

## Keyless authentication {#keyless}

Instead of storing a key, a build can authenticate with an OIDC id token from its TeamCity server, see
[Keyless pipelines](../concepts/federation). TeamCity issues them with JetBrains'
[OIDC JWT plugin](https://plugins.jetbrains.com/plugin/32840-oidc-jwt/) (TeamCity 2025.11.1 or later): install it and,
if needed, set it up under **Administration** → **Integrations** → **OIDC Tokens**.

The tokens' issuer is `https://teamcity.example.com/app/oidc-jwt`, with the keys at `/app/oidc-jwt/.well-known/…`. The
Credible server must reach them over `https`: if it can't reach TeamCity, host the two documents elsewhere and set the
plugin's **Issuer URL**, as the plugin's documentation describes. Allow the issuer on the Credible server, named
`TeamCity` so that the admin UI's preset fills it in:

```sh
Credible__Authentication__FederatedIssuers__TeamCity=https://teamcity.example.com/app/oidc-jwt
```

A token's subject is the path of internal IDs from the root project down to the build configuration, e.g.
`_Root:project31:project32:bt32`, and its claims include `project_external_id`, `build_type_external_id`,
`branch_display_name`, `branch_is_default`, `is_personal` and `agent_pool`. Internal IDs don't change when a project
or build configuration is renamed or moved; the REST API shows them, e.g.
`/app/rest/buildTypes/id:MyProject_Deploy?fields=internalId`.

Add a federated credential to the client (**Clients** → **Federated credentials**, preset TeamCity) with the issuer, the
build configuration's internal ID (subject `*:bt32`) or a project's (`*:project32:*`, its build configurations and
those of its subprojects), and optionally a branch (a condition on `branch_display_name`).

Then add the build feature **OIDC Token (in build parameters)** to the build configuration, with the parameter
`env.TEAMCITY_BUILD_OIDC_TOKEN` and the credential's audience, the server's issuer by default (e.g.
`https://credible.example.com/`); without an audience the token's audience is TeamCity's issuer. Run the CLI with
`--federated teamcity` and the client's ID, no key:

```kotlin
params {
    param("env.Credible__Server__Url", "https://credible.example.com")
    param("env.Credible__Authentication__ClientId", "3f0c…") // the client's ID, not secret
    param("env.CREDIBLE_FEDERATED", "teamcity")
    param("env.CREDIBLE_ENVIRONMENT", "production")
}
```

The CLI reads the token from `TEAMCITY_BUILD_OIDC_TOKEN`. The feature issues it when the build starts, valid for the
build's timeout plus 10 minutes (10 minutes without a timeout): give the build a timeout, and keep it under the
server's `FederatedTokenMaxLifetime` (24 hours), or the server refuses the token. The plugin's other build feature,
**OIDC Token (on demand via HTTP request)**, isn't supported by the CLI.

Personal builds (remote runs with local changes) have a subject whose IDs start with `user{id}_`, e.g.
`user1__Root:user1_project31:user1_project32:user1_bt32`, so they don't match a credential for the build
configuration. A credential with only claim conditions should add `is_personal` = `false`.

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
