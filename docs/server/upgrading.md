# Upgrading

The server migrates the database schema on startup, so upgrading is replacing the server and starting it again.

::: warning Before version 1.0
A new version can change the API, the CLI, the configuration and the database without a migration path. Read the
[changelog](https://github.com/loreggia/credible/blob/main/CHANGELOG.md) of every version between yours and the new one
before upgrading, especially its **Changed** and **Removed** sections.
:::

## Before upgrading

- **Back up the database.** The server only migrates forward: going back to an older version means
  restoring the backup taken before the upgrade.
- **Keep the encryption key.** If [encryption](./encryption) is configured, the backup is only readable with the same
  KEK; keep it with the backup.
- **Stop every instance.** Start the new version once all instances of the old one have stopped, so that no old
  instance runs against the migrated database.

## Docker

Pull the new image and recreate the container with the same configuration and volumes. Use a version tag (`1.2.3`, or
`1.2` for the patches of a minor version), not `latest`, so that a container only changes version when you choose
to:

```sh
docker pull loreggia/credible:1.2.3
docker rm -f credible
docker run -d --name credible ... loreggia/credible:1.2.3
```

With Docker Compose, change the tag in `compose.yaml`, then:

```sh
docker compose pull
docker compose up -d
```

The data protection keys and the generated [token certificates](./token-certificates) are in the database, so
signed-in users stay signed in and issued tokens stay valid across the upgrade.

## Self-hosted

Stop the server, replace the files of its folder with those of the new release package, keeping your
`appsettings.json` (and other files you added, e.g. certificates), and start it again.

## The CLI

Update the CLI to the same version as the server, e.g. with the install script:

```sh
curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.3
```

Pipelines that pin the version (see [Pipelines](../ci-cd/#_3-install-the-cli)) need the new version in their
configuration, and those that use the image [`loreggia/credible-cli`](../cli/installation#docker) its new tag.
