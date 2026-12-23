# Environments

Environments (e.g. `development`, `staging`, `production`) are managed in the admin UI; users need a role with Write
on Environments to change them, and everyone can list them, e.g. with
[`environment list`](../cli/commands#environment-list). They're listed in the order of the Environments page, wherever
one can be picked too: a new environment comes last, and **Move up** and **Move down** in its "More actions" menu change
its place.

A [secret](./secrets) has a default value and can override it per environment, e.g. a different connection string in
`production`. The CLI's `--environment` (`-e`) picks the environment whose values `secret get`, `run`, `export`, `pull`
and `transform` (for its placeholders) read: the environment's override if the secret has one, else the default value.
Without it, the default values are read. An unknown environment name fails like a missing secret.

The environment can also come from `CREDIBLE_ENVIRONMENT`, a project's [`credible.json`](../cli/manifest) or the
[profile](../cli/configuration#profiles).

A folder permission can be [limited to environments](./folders-and-permissions#limited-to-environments), e.g. so that
the client of a staging pipeline can't read the `production` overrides.
