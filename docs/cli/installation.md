# Installation

The CLI is a single executable, `credible`. Install it with the install script, which downloads the release for your
platform, checks it against the release's `checksums.txt` and puts it in `~/.local/bin` (Linux, macOS) or
`%LOCALAPPDATA%\Programs\credible` (Windows):

::: code-group

```sh [Linux, macOS]
curl -fsSL https://credible.lloreggia.ch/install.sh | sh
```

```powershell [Windows]
irm https://credible.lloreggia.ch/install.ps1 | iex
```

:::

The scripts take a version and a directory (`sh -s -- --version 1.2.0 --dir /usr/local/bin`; `-Version` and
`-InstallDir` in PowerShell, which also takes `-AddToPath`), or the environment variables `CREDIBLE_VERSION` and
`CREDIBLE_INSTALL_DIR`. On GitHub Actions and Azure DevOps they add the directory to the `PATH` of the next steps.

To pass options to the PowerShell script, run it as a script block:

```powershell
& ([scriptblock]::Create((irm https://credible.lloreggia.ch/install.ps1))) -Version 1.2.0 -AddToPath
```

## Release archives

Or download the archive for your platform from the [releases](https://github.com/loreggia/credible/releases):
`credible-cli-<os>-<arch>.tar.gz` for `linux-x64`, `linux-arm64`, `osx-x64` and `osx-arm64`, and
`credible-cli-win-x64.zip`. Each holds only the executable.

## Docker

The image [`loreggia/credible-cli`](https://hub.docker.com/r/loreggia/credible-cli) (amd64 and arm64) has `credible`
as its entrypoint, and also works on musl-based distributions such as Alpine, which the binaries don't support:

```sh
docker run --rm \
  -e Credible__Server__Url=https://credible.example.com \
  -e Credible__Authentication__ClientId=my-pipeline \
  -e Credible__Authentication__ClientKey="$(cat client-key.pem)" \
  loreggia/credible-cli secret get --secret Apps/Web/DbPassword
```

Files are written to the working directory `/work`; mount a directory there to keep them, e.g. `-v "$PWD:/work"`. The
CLI runs as the non-root user `app` (UID 1654), which needs to be able to write to it.

## Updating

`credible update` installs the latest release over the CLI, and `credible update --check` only tells whether there is
one (exit code 40 when there is, see the [command](./commands#update)). The CLI is replaced where it is, so it needs to
be able to write to its directory: run it with `sudo` (or in a terminal as administrator on Windows) if it's installed
in a system directory such as `/usr/local/bin`; it checks that before downloading anything.

It downloads from `CREDIBLE_DOWNLOAD_URL` too, like the install script, but only over https (the checksums don't
protect a download over http, as they come over the same connection). To find the latest version, the releases' URL
has to redirect `<url>/latest` to the release's tag (`.../tag/v1.2.0`, as GitHub does) or
`<url>/latest/download/checksums.txt` to the release's file (`.../download/v1.2.0/checksums.txt`); on a mirror that
does neither, pass the version with `credible update --version 1.2.0`.

On your own computer the CLI also tells you after a command when a newer release is available. It looks at most once a
day, while the command runs, and not in CI (`CI`, `TF_BUILD`, `GITHUB_ACTIONS`, ...), in the Docker image, or when
stderr is redirected. Turn it off with `CREDIBLE_NO_UPDATE_CHECK=1` or `"updateCheck": false` in the CLI's
[`config.json`](./configuration#files).

In pipelines, install a fixed version with the install script instead, so a release doesn't change a build. To update
the Docker image, pull a newer tag: the image's user can't replace the CLI, and an update inside a container would be
lost when it's recreated anyway.

## Next

`credible --help` lists the commands and their options, e.g. `credible secret get --help`. Then
[sign in](./authentication), or see the [commands](./commands).
