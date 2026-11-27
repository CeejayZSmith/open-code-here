#!/bin/sh
# och bootstrap installer.
#
#   curl -fsSL https://raw.githubusercontent.com/ceejayzsmith/open-code-here/main/scripts/bootstrap.sh | sh
#
# Downloads the AOT binary for this platform from GitHub Releases, verifies its
# SHA-256 checksum, installs it to ~/.local/bin, and runs `och install`.
# Overridable via env: OCH_VERSION, OCH_PREFIX, OCH_REPO.
set -eu

REPO="${OCH_REPO:-ceejayzsmith/open-code-here}"
VERSION="${OCH_VERSION:-latest}"
PREFIX="${OCH_PREFIX:-$HOME/.local/bin}"

err() { echo "och: $*" >&2; exit 1; }
info() { echo "och: $*"; }

# --- platform detection ------------------------------------------------------
os="$(uname -s)"
case "$os" in
  Linux) ;;
  *) err "unsupported OS '$os' (Linux only for now)." ;;
esac

arch="$(uname -m)"
case "$arch" in
  x86_64|amd64) rid="linux-x64" ;;
  aarch64|arm64) rid="linux-arm64" ;;
  *) err "unsupported architecture '$arch'." ;;
esac

need() { command -v "$1" >/dev/null 2>&1 || err "missing required tool: $1"; }
need curl
need tar
need sha256sum

# --- resolve download URL ----------------------------------------------------
if [ "$VERSION" = "latest" ]; then
  base="https://github.com/$REPO/releases/latest/download"
else
  base="https://github.com/$REPO/releases/download/$VERSION"
fi
asset="och-$rid.tar.gz"

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

info "downloading och ($rid, $VERSION)"
curl -fsSL "$base/$asset" -o "$tmp/$asset" || err "download failed: $base/$asset"
curl -fsSL "$base/SHA256SUMS" -o "$tmp/SHA256SUMS" || err "checksum download failed"

info "verifying checksum"
( cd "$tmp" && grep " $asset\$" SHA256SUMS | sha256sum -c - ) || err "checksum verification failed"

info "installing to $PREFIX"
mkdir -p "$PREFIX"
tar -xzf "$tmp/$asset" -C "$tmp"
install -m 0755 "$tmp/och" "$PREFIX/och"

case ":$PATH:" in
  *":$PREFIX:"*) ;;
  *) info "note: $PREFIX is not on PATH; add it or run 'och install --modify-path'." ;;
esac

info "running 'och install'"
"$PREFIX/och" install || err "post-install step failed"

info "done. run 'och --help' to get started."
