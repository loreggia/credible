# Keyless pipelines (federation)

GitHub Actions, GitLab CI, Azure Pipelines, Bitbucket Pipelines and TeamCity (with JetBrains' OIDC JWT plugin) give
each job a short-lived OpenID Connect **id token** that says which repository, branch, environment or build
configuration the job runs for. A [client](./clients) can trust such tokens
through **federated credentials** (workload identity federation): a job whose id token matches one of them authenticates
as the client, so the pipeline stores no key that someone has to rotate. Clients keep their [keys](./clients#keys); a
client can have both.

## How it works

1. The CLI asks the CI system for the job's id token, for the audience Credible expects.
2. It sends the token to the server instead of a signed key assertion, with the client's ID (a client credentials
   request with the token as the `jwt-bearer` client assertion, RFC 7523).
3. The server checks the token and issues an access token for the client.

The server accepts the token only if:

- its issuer (`iss`) is one of the server's **allowed issuers** (`Credible:Authentication:FederatedIssuers`, see
  [Configuration](../server/configuration#federated-pipelines)), and is the issuer of one of the client's federated
  credentials;
- it is signed with one of the issuer's current keys (from its `/.well-known/openid-configuration`), isn't expired,
  isn't valid only later (`nbf`), and expires within 24 hours (`FederatedTokenMaxLifetime`, with 10 minutes' tolerance);
- its audience (`aud`) is the credential's audience;
- its subject (`sub`) matches the credential's subject, and every claim condition matches the claim of that name.

A credential's subject and claim conditions are patterns: `*` matches any text, everything else must be equal (case
sensitive). An array claim matches when one of its values does.

A token may be used more than once until it expires: GitLab gives a job one token for the whole job, so every `credible`
command of the job sends the same one. Key assertions remain single use.

Each token issued this way updates the credential's **Last used** and is recorded in the audit log (`Login`, with the
token's subject); a request the server refuses isn't.

## Adding a federated credential

On the admin UI's **Clients** page, open **Federated credentials** on the client's row and add one. The presets build
the issuer and subject from what you know about the pipeline:

| CI system           | Issuer                                                                                                    | Subject                                                                                                | Audience                                                  |
| ------------------- | --------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------ | --------------------------------------------------------- |
| GitHub Actions      | `https://token.actions.githubusercontent.com`                                                             | `repo:acme/web:ref:refs/heads/main`, `…:environment:production`, or with IDs `repo:acme@123/web@456:…` | the server, by default                                    |
| GitLab CI           | `https://gitlab.com` or your instance                                                                     | `project_path:acme/web:ref_type:branch:ref:main`                                                       | the job's `id_tokens` `aud`                               |
| Azure Pipelines     | `https://login.microsoftonline.com/{tenant}/v2.0` (or the older `https://vstoken.dev.azure.com/{org ID}`) | the connection's subject identifier, as shown                                                          | `api://AzureADTokenExchange` (Entra: its ID `fb60f99c-…`) |
| Bitbucket Pipelines | `https://api.bitbucket.org/2.0/workspaces/{workspace}/pipelines-config/identity/oidc`                     | `{repository UUID}:*` (or `{repository UUID}:{environment UUID}:*`), and the `branchName` claim        | the step's `oidc: audiences`                              |
| TeamCity            | `https://{server}/app/oidc-jwt` (or the plugin's issuer URL)                                              | `*:{build configuration ID}` or `*:{project ID}:*` (internal IDs), and the `branch_display_name` claim | the build feature's audience                              |

The default audience is the server's issuer, e.g. `https://credible.example.com/` (the federated credential form shows it); the CLI asks
GitHub for it unless `--federated-audience` says otherwise. **Other** takes any allowed issuer, audience, subject and
claim conditions, e.g. for a self-hosted CI system. The guides show the pipeline side:
[GitHub Actions](../ci-cd/github-actions#keyless), [GitLab CI](../ci-cd/gitlab#keyless) and
[Azure DevOps](../ci-cd/azure-devops#keyless), [Bitbucket Pipelines](../ci-cd/bitbucket#keyless) and
[TeamCity](../ci-cd/teamcity#keyless).

Managing federated credentials needs Write on Clients, like adding a key.

## Keeping the scope narrow

Whoever can run a job whose token matches a credential can read what the client can. Scope each credential to what you
would give the key to:

- **Pin the branch or environment.** `repo:acme/web:*` trusts every branch and every pull request of the repository,
  including branches anyone with write access can push. Prefer a protected branch or tag, or a deployment environment
  with protection rules: on GitHub a job with `environment: production` has the subject
  `repo:acme/web:environment:production` (and no longer the branch), so the environment's required reviewers and
  branch rules apply.
- **Pull requests from forks:** GitHub doesn't give `pull_request` runs of forks an id token, so they can't
  authenticate. `pull_request_target` runs, however, run in the context of the base repository with its permissions,
  while the pull request's code is at hand: don't give such workflows `id-token: write` together with code from a fork.
  On GitLab, rely on protected branches and tags: `ref_type:branch:ref:main` matches any pipeline on `main`, so protect
  `main`.
- **Claim conditions** narrow further, e.g. `repository_owner_id` (stays the same when an owner is renamed and its
  name is taken over), `job_workflow_ref` for a reusable workflow, or GitLab's `ref_protected` = `true`.
- **Mind what `*` crosses:** it matches any text, including `/` and `:`. `repo:acme*` would also match
  `repo:acme-evil/app`, so the server requires the GitHub owner and the GitLab top-level group to be written out up to
  the `/` after it (`repo:acme/*` is fine). An Azure Pipelines subject identifier can't have a `*` at all, and in a
  TeamCity subject a `*` must stand for whole IDs between the colons (`*:project32:*`, not `*project32*`).
- The server also refuses a credential whose subject is only `*` without conditions, a credential with neither a
  subject nor a claim condition, claim conditions of only `*`, and conditions on `iss`, `aud`, `sub`, `exp`, `nbf`,
  `iat` or `jti` (the issuer, audience and subject have their own fields).
- **Allowed issuers:** only issuers in `Credible:Authentication:FederatedIssuers` can be used; remove the ones you
  don't use (an empty value disables a default), and add your self-hosted GitLab's or TeamCity's issuer if you have
  one.

::: warning Azure DevOps shares its audience with Entra ID
Azure Pipelines issues tokens only for an Azure Resource Manager service connection with workload identity
federation, and always for the audience `api://AzureADTokenExchange`. Such a token could also be exchanged at Microsoft
Entra ID for the connection's Azure identity, so Credible could do what that identity may. Use a connection whose
identity has no Azure permissions beyond what the pipeline needs, e.g. one created for Credible only.
:::
