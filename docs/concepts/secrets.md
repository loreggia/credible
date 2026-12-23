# Secrets

Secrets are addressed by their path, `<folder>/<subfolder>/<secret>` (case-insensitive), e.g. `Apps/Web/DbPassword`.
A secret holds either a text value or a file (e.g. a certificate). It has a default value and can override it per
[environment](./environments), e.g. a different connection string in `production`.

The CLI reads values with [`secret get`](../cli/commands#secret-get) and files with
[`secret get-file`](../cli/commands#secret-get-file), or all the secrets a project needs at once with
[`run`, `export` and `pull`](../cli/manifest). Who can read and change them is set by the
[folder permissions](./folders-and-permissions).

## Versions

Every value that's set is kept as a version, counted per secret and environment (the default value and each
override separately). [`secret versions`](../cli/commands#secret-versions) lists them, and `secret get` and
`secret get-file` take `--version <n>` to read an older version; reading one is recorded in the audit log. In the
admin UI, a saved value's history shows its versions, and restoring one saves it again as the newest version. The
server keeps `Credible:Secrets:MaxVersions` versions of each value and removes older ones every hour.

## Revocation

A value that leaked or must not be used anymore can be revoked in the admin UI: the current version of the default
value or of one override, so the other environments keep working. Reading a revoked value fails with `410 Gone`, and
the CLI exits with code 32. Setting a new value replaces it (as a new version), or the revocation can be undone. The
history keeps which versions were revoked; those can't be read or restored.

## Expiry

The default value and each override can have an expiry date, so rotations aren't missed. An expired value is still
served: the response says when it expires (also in the `X-Credible-Expires-At` and `X-Credible-Expired` headers), and
`secret get`, `secret get-file`, `run`, `export` and `pull` print a warning to stderr for a value that expires within
`Credible:Secrets:ExpiryWarningDays` or has expired, e.g. `WARN Apps/Db expires in 6 days.`. Pass `--fail-on-expired`
to exit with code 33 instead for an expired value. With `Credible:Secrets:BlockExpired` the server refuses expired
values like revoked ones.

Once a day the server mails the folder's writers (or `Credible:Secrets:ExpiryNotificationRecipients`) when a value
starts to expire soon and when it has expired, once each; changing the expiry starts over. The admin UI shows the
expiry of the chosen environment's value in the folder view, with a warning icon when another environment's value
expires soon or has expired (its tooltip names the environment), can list only the values that expire soon, and the
home page lists them across the folders you can read under Needs attention. To find them from a pipeline, [search](./search) for `is:expiring`.
