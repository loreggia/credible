#!/bin/sh
# Installs the Credible CLI (`credible`) on Linux and macOS from the GitHub releases of loreggia/credible.
#
#   curl -fsSL https://credible.lloreggia.ch/install.sh | sh
#   curl -fsSL https://credible.lloreggia.ch/install.sh | sh -s -- --version 1.2.0 --dir /usr/local/bin
#
# Options (or environment variables):
#   --version X.Y.Z  CREDIBLE_VERSION      the version to install; default: the latest release
#   --dir DIR        CREDIBLE_INSTALL_DIR  where to put `credible`; default: ~/.local/bin
#                    CREDIBLE_DOWNLOAD_URL where the releases are downloaded from, for mirrors; default:
#                                          https://github.com/loreggia/credible/releases
#
# The archive is checked against the release's checksums.txt (SHA-256). On GitHub Actions and Azure DevOps the
# directory is added to the PATH of the next steps. Needs curl or wget, tar, and sha256sum or shasum.
# Documentation: https://credible.lloreggia.ch/cli/installation
set -eu

version="${CREDIBLE_VERSION:-}"
install_dir="${CREDIBLE_INSTALL_DIR:-}"
download_url="${CREDIBLE_DOWNLOAD_URL:-https://github.com/loreggia/credible/releases}"

fail() {
    echo "credible install: $*" >&2
    exit 1
}

while [ $# -gt 0 ]; do
    case "$1" in
    --version)
        [ $# -ge 2 ] || fail "--version needs a value"
        version="$2"
        shift 2
        ;;
    --dir)
        [ $# -ge 2 ] || fail "--dir needs a value"
        install_dir="$2"
        shift 2
        ;;
    -h | --help)
        cat <<'EOF'
Installs the Credible CLI (credible).

  --version X.Y.Z  the version to install (CREDIBLE_VERSION); default: the latest release
  --dir DIR        where to put credible (CREDIBLE_INSTALL_DIR); default: ~/.local/bin
EOF
        exit 0
        ;;
    *) fail "unknown option '$1' (options: --version X.Y.Z, --dir DIR)" ;;
    esac
done

if [ -z "$install_dir" ]; then
    [ -n "${HOME:-}" ] || fail "HOME isn't set, pass --dir"
    install_dir="$HOME/.local/bin"
fi

# The runtime identifier of this machine, as in the asset names (credible-cli-<os>-<arch>.tar.gz)
case "$(uname -s)" in
Linux)
    os=linux
    # The binaries are built against glibc; Alpine and other musl distributions can use the Docker image
    if [ -f /etc/alpine-release ] || (ldd --version 2>&1 | grep -qi musl); then
        fail "musl-based Linux (e.g. Alpine) isn't supported; use the Docker image loreggia/credible-cli instead"
    fi
    ;;
Darwin) os=osx ;;
*) fail "unsupported OS '$(uname -s)'; on Windows use install.ps1" ;;
esac

case "$(uname -m)" in
x86_64 | amd64) arch=x64 ;;
aarch64 | arm64) arch=arm64 ;;
*) fail "unsupported architecture '$(uname -m)'" ;;
esac

# A shell running under Rosetta reports x86_64 on Apple silicon; install the native binary anyway
if [ "$os" = osx ] && [ "$arch" = x64 ] && [ "$(sysctl -n hw.optional.arm64 2>/dev/null || true)" = 1 ]; then
    arch=arm64
fi

asset="credible-cli-$os-$arch.tar.gz"

if [ -n "$version" ]; then
    base="$download_url/download/v${version#v}"
else
    base="$download_url/latest/download"
fi

download() {
    if command -v curl >/dev/null 2>&1; then
        curl -fsSL --retry 3 -o "$2" "$1"
    elif command -v wget >/dev/null 2>&1; then
        wget -q -O "$2" "$1"
    else
        fail "curl or wget is needed"
    fi
}

sha256() {
    if command -v sha256sum >/dev/null 2>&1; then
        sha256sum "$1" | cut -d ' ' -f 1
    elif command -v shasum >/dev/null 2>&1; then
        shasum -a 256 "$1" | cut -d ' ' -f 1
    else
        fail "sha256sum or shasum is needed to check the download"
    fi
}

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT INT TERM

echo "Downloading $base/$asset"
download "$base/$asset" "$tmp/$asset" || fail "the download failed; check the version (${version:-latest})"
download "$base/checksums.txt" "$tmp/checksums.txt" || fail "the download of checksums.txt failed"

expected="$(awk -v asset="$asset" '$2 == asset || $2 == "*" asset { print $1 }' "$tmp/checksums.txt")"
[ -n "$expected" ] || fail "checksums.txt has no entry for $asset"
actual="$(sha256 "$tmp/$asset")"
[ "$actual" = "$expected" ] || fail "the checksum of $asset doesn't match (expected $expected, got $actual)"

tar -xzf "$tmp/$asset" -C "$tmp"
mkdir -p "$install_dir"
# Replace the file instead of writing into it, so a running `credible` isn't affected
cp "$tmp/credible" "$install_dir/credible.tmp"
chmod 755 "$install_dir/credible.tmp"
mv -f "$install_dir/credible.tmp" "$install_dir/credible"

echo "Installed $("$install_dir/credible" --version 2>/dev/null || echo credible) to $install_dir/credible"

# Put the directory on the PATH of the next pipeline steps, or tell how
if [ -n "${GITHUB_PATH:-}" ]; then
    echo "$install_dir" >>"$GITHUB_PATH"
elif [ -n "${TF_BUILD:-}" ]; then
    echo "##vso[task.prependpath]$install_dir"
else
    case ":$PATH:" in
    *":$install_dir:"*) ;;
    *) echo "Add $install_dir to your PATH, e.g. in your shell profile: export PATH=\"$install_dir:\$PATH\"" ;;
    esac
fi
