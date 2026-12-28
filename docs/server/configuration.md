# Configuration

The settings are read from `appsettings.json` and from environment variables, where `:` becomes `__`, e.g.
`Credible:Database:Provider` is `Credible__Database__Provider`. They are checked on startup; if one is missing or
invalid, the server prints `Invalid configuration: ...` and exits with code 1.

For example, with PostgreSQL:

```sh
Credible__Database__Provider=PostgreSql
ConnectionStrings__Database="Host=db;Database=credible;Username=credible;Password=..."
Credible__Authentication__Authority=https://credible.example.com
ConnectionStrings__Smtp="Endpoint=smtp://smtp.example.com:587;Username=user;Password=password"
```

## Database

| Setting                      | Default                   | Description                            |
| ---------------------------- | ------------------------- | -------------------------------------- |
| `Credible:Database:Provider` | `Sqlite`                  | `Sqlite`, `SqlServer` or `PostgreSql`  |
| `ConnectionStrings:Database` | `Data Source=credible.db` | The connection string for the provider |

## Authentication

| Setting                                                    | Default                              | Description                                                                                 |
| ---------------------------------------------------------- | ------------------------------------ | ------------------------------------------------------------------------------------------- |
| `Credible:Authentication:Authority`                        | **required**                         | The public URL of the server, e.g. `https://credible.example.com`                           |
| `Credible:Authentication:UiRedirectUrls`                   |                                      | Additional redirect URLs for the admin UI's OAuth client, e.g. for an API tool              |
| `Credible:Authentication:AllowRegistration`                | `false`                              | Let visitors create a local account on the registration page                                |
| `Credible:Authentication:SigningCertificate:Path`          |                                      | A PFX file for signing the issued tokens, see [Token certificates](./token-certificates)    |
| `Credible:Authentication:SigningCertificate:Password`      |                                      | The password of the PFX file                                                                |
| `Credible:Authentication:SigningCertificate:Thumbprint`    |                                      | Instead of `Path`: the thumbprint of a certificate in the personal ("My") certificate store |
| `Credible:Authentication:SigningCertificate:StoreLocation` | `CurrentUser`                        | The store for `Thumbprint`: `CurrentUser` or `LocalMachine`                                 |
| `Credible:Authentication:EncryptionCertificate:...`        |                                      | The same for the certificate that encrypts the issued tokens                                |
| `Credible:Authentication:AzureAd:IsEnabled`                | `false`                              | Allow signing in with Microsoft Entra ID (Azure AD)                                         |
| `Credible:Authentication:AzureAd:TenantId`                 |                                      | The directory (tenant) ID                                                                   |
| `Credible:Authentication:AzureAd:ApplicationId`            |                                      | The application (client) ID of the app registration                                         |
| `Credible:Authentication:AzureAd:Instance`                 | `https://login.microsoftonline.com/` | The sign-in authority                                                                       |
| `Credible:Authentication:AzureAd:AllowRegistration`        | `true`                               | Create an account for an Azure AD login without a matching one                              |

For Azure AD, add `<Authority>/signin-oidc` as a web redirect URI of the app registration.

### Federated pipelines

Pipelines can authenticate as a client with their CI system's OIDC id token, see
[Keyless pipelines](../concepts/federation). The server only trusts the issuers listed here:

| Setting                                                | Default                                                                     | Description                                                                                                                                                                                                                                                                                                                     |
| ------------------------------------------------------ | --------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Credible:Authentication:FederatedIssuers:GitHub`      | `https://token.actions.githubusercontent.com`                               | GitHub Actions                                                                                                                                                                                                                                                                                                                  |
| `Credible:Authentication:FederatedIssuers:GitLab`      | `https://gitlab.com`                                                        | GitLab.com                                                                                                                                                                                                                                                                                                                      |
| `Credible:Authentication:FederatedIssuers:AzureDevOps` | `https://vstoken.dev.azure.com/*`                                           | Older Azure Pipelines connections; `*` is the organization ID. Retired on 1 July 2027                                                                                                                                                                                                                                           |
| `Credible:Authentication:FederatedIssuers:Bitbucket`   | `https://api.bitbucket.org/2.0/workspaces/*/pipelines-config/identity/oidc` | Bitbucket Pipelines; `*` is the workspace                                                                                                                                                                                                                                                                                       |
| `Credible:Authentication:FederatedIssuers:<name>`      |                                                                             | Another issuer, e.g. a self-managed GitLab (`https://gitlab.example.com`), or your Entra ID tenant for Azure Pipelines newer connections (`https://login.microsoftonline.com/{tenant ID}/v2.0`); name a TeamCity server's issuer `TeamCity` (`https://teamcity.example.com/app/oidc-jwt`), so the admin UI's preset fills it in |
| `Credible:Authentication:FederatedTokenMaxLifetime`    | `1.00:00:00`                                                                | Refuse id tokens that are valid for longer than this from now (24 hours), with 10 minutes' tolerance (Azure Pipelines' tokens are valid for 24 hours and 5 minutes)                                                                                                                                                             |

An issuer must be an `https` URL; its keys are read from `<issuer>/.well-known/openid-configuration`, so the server
must reach it. A `*` matches one path segment (no `/`, `?`, `#` or `@`); keep it in the path, as a wildcard in the host
would trust every host it matches. An issuer with user info, a query or a fragment is refused, as is one that isn't
written in its normal form (lowercase host, no default port). Set a default to an empty value to turn it off, e.g.
`Credible__Authentication__FederatedIssuers__GitLab=`. Removing an issuer makes its federated credentials stop
working; they stay on the clients.

## Encryption

| Setting                                       | Description                                                                            |
| --------------------------------------------- | -------------------------------------------------------------------------------------- |
| `Credible:Encryption:Key`                     | A key that encrypts the sensitive data in the database, see [Encryption](./encryption) |
| `Credible:Encryption:Certificate:...`         | Instead of `Key`: a certificate with an RSA key, set like `SigningCertificate`         |
| `Credible:Encryption:PreviousKey`             | The key used before, while rotating the KEK                                            |
| `Credible:Encryption:PreviousCertificate:...` | Instead of `PreviousKey`: the certificate used before                                  |

| Setting                             | Default                                | Description                                                                                         |
| ----------------------------------- | -------------------------------------- | --------------------------------------------------------------------------------------------------- |
| `Credible:TransportEncryption:Mode` | `Required` (`Optional` in Development) | Whether sensitive values may travel unencrypted, see [Transport encryption](./transport-encryption) |

## Email

The server sends the account emails (e.g. password reset) and the [expiry](../concepts/secrets#expiry) mails.

| Setting                          | Default                     | Description                                            |
| -------------------------------- | --------------------------- | ------------------------------------------------------ |
| `Credible:Email:Provider`        | `Smtp`                      | `Smtp` or `SendGrid`                                   |
| `Credible:Email:FromAddress`     | `credible@<authority host>` | The sender address                                     |
| `Credible:Email:FromName`        |                             | The sender name                                        |
| `ConnectionStrings:Smtp`         |                             | The SMTP server and credentials, see below             |
| `Credible:Email:Smtp:EnableSsl`  | `true`                      | Use TLS for SMTP                                       |
| `Credible:Email:Timeout`         | `00:00:10`                  | How long sending a mail may take before it's cancelled |
| `Credible:Email:SendGrid:ApiKey` |                             | The SendGrid API key                                   |

The SMTP connection string is `Endpoint=smtp://<host>:<port>;Username=<user>;Password=<password>`, with port 25 if the
endpoint has none; leave out `Username` and `Password` to send without authentication. The user name and the password
are taken as they are, without any encoding: only a value that contains a `;` needs double quotes around it (or single
quotes, if it contains a double quote; a quote of the same kind inside the value is doubled), for example
`Password="pa;ss"`. The credentials can also be part of the endpoint (`smtp://<user>:<password>@<host>:<port>`), but
then they must be percent-encoded (in PowerShell: `[uri]::EscapeDataString('<password>')`); `Username` and `Password`
win over them.

## Language

The admin UI, the account pages, the server's messages and the mails are available in English and German. By default,
everyone sees the language their browser asks for, or English if it isn't available, with dates and numbers in the
browser's region. The language menu in the header, also on the login page, chooses another language: in this browser
and on the account, so it also applies in other browsers after signing in there. A language chosen before signing in is
saved to the account when signing in, unless the account already has one, which then applies.

Mails are in the language chosen on the recipient's account. Without one, a mail that users ask for themselves, e.g. to
reset their password, is in the language of the page, and any other mail in the default language:

| Setting                                 | Default | Description                                                              |
| --------------------------------------- | ------- | ------------------------------------------------------------------------ |
| `Credible:Localization:DefaultLanguage` | `en`    | `en` or `de`: the language of mails to recipients who haven't chosen one |

The CLI is in English, and so are the server's log and the messages the CLI and other API clients get, unless they ask
for another language with an `Accept-Language` header.

## HTTP

| Setting                                | Default | Description                                            |
| -------------------------------------- | ------- | ------------------------------------------------------ |
| `Credible:Http:EnableHttpsRedirection` | `true`  | Redirect HTTP requests to HTTPS                        |
| `Credible:Http:EnableHsts`             | `true`  | Send HSTS headers (not in the Development environment) |

See also [Behind a reverse proxy](./installation#behind-a-reverse-proxy).

## Secrets

| Setting                                         | Default   | Description                                                                                 |
| ----------------------------------------------- | --------- | ------------------------------------------------------------------------------------------- |
| `Credible:Secrets:MaxFileSize`                  | `5242880` | The largest file a file secret can hold, per environment, in bytes                          |
| `Credible:Secrets:MaxVersions`                  | `20`      | Versions kept of each secret's default value and of each override (0 keeps all)             |
| `Credible:Secrets:ExpiryWarningDays`            | `14`      | Days before a value expires that it shows as expiring and a mail is sent                    |
| `Credible:Secrets:BlockExpired`                 | `false`   | Refuse expired values like revoked ones (`410 Gone`) instead of serving them with a warning |
| `Credible:Secrets:ExpiryNotificationRecipients` |           | Where expiry mails go; if empty, to the users with Write on the secret's folder             |

See [Secrets](../concepts/secrets) for versions, revocation and expiry.

## Runtime settings

Administrators can change some settings without a restart on the admin UI's **Settings** page: registration, the email
settings (except `ConnectionStrings:Smtp`), the `Credible:Secrets` settings, except the expiry notification
recipients, and the default language of mails. The changes are stored in the database and take effect right away; other instances pick them up within a
minute. They're validated like the configuration on startup, so an invalid value is refused instead of saved.

The page shows only the settings of the selected email provider: the SMTP settings for `Smtp`, the SendGrid API key for
`SendGrid`; the other provider's settings keep their values. Durations and sizes are entered as a number with a unit
(seconds to days, bytes to GB, where 1 MB is 1024 KB) and stored as in the configuration, e.g. `00:00:10` and
`5242880`. Save and Discard stay at the bottom of the window with the number of unsaved changes.

A value from the database wins over `appsettings.json`, but environment variables and command-line arguments win over
the database: a setting set that way is shown as locked. `Credible:Database:*` and `ConnectionStrings:*` are never read
from the database. The SendGrid API key is never shown again once it's saved and is left out of the audit log; like
the secrets it's encrypted if [encryption](./encryption) is configured. To keep it out of the database, set it with an
environment variable instead.

The ASP.NET Core data protection keys (for the login cookies) are kept in the database too, so all instances share them
and they survive container updates.
