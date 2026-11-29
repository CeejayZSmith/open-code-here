#!/bin/sh
# Installs OpenCodeHere (`och`).
#
# From a release:
#   curl -fsSL https://raw.githubusercontent.com/CeejayZSmith/open-code-here/main/install.sh | sh
#
# From a local build (after ./build.sh):
#   ./install.sh
#
# Env:
#   OCH_VERSION   tag to install (default: latest)
#   OCH_PREFIX    install root (default: $XDG_DATA_HOME/och)
set -eu

REPO="CeejayZSmith/open-code-here"
VERSION="${OCH_VERSION:-latest}"
PREFIX="${OCH_PREFIX:-${XDG_DATA_HOME:-$HOME/.local/share}/och}"
BIN_DIR="$PREFIX/bin"
LOCAL="$(cd "$(dirname "$0")" 2>/dev/null && pwd)/publish"

say() { printf '%s\n' "$*"; }
die() { printf 'install.sh: %s\n' "$*" >&2; exit 1; }

case "$(uname -m)" in
    x86_64|amd64) RID=linux-x64 ;;
    aarch64|arm64) RID=linux-arm64 ;;
    *) die "unsupported architecture: $(uname -m) (only x86_64 and arm64 are published)" ;;
esac

[ "$(uname -s)" = Linux ] || die "och is only supported on Linux"

command -v docker >/dev/null 2>&1 || say "warning: docker is not on PATH; och needs it to run"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

if [ -f "$LOCAL/och" ]; then
    say "Installing from local build in $LOCAL"
    binary="$LOCAL/och"
else
    if [ "$VERSION" = latest ]; then
        url="https://github.com/$REPO/releases/latest/download"
    else
        url="https://github.com/$REPO/releases/download/$VERSION"
    fi

    say "Downloading och ($RID, $VERSION)"
    curl -fsSL --retry 3 "$url/och-$RID.tar.gz" -o "$work/och.tar.gz" \
        || die "no release found at $url (see https://github.com/$REPO/releases)"

    if curl -fsSL --retry 3 "$url/SHA256SUMS" -o "$work/SHA256SUMS" 2>/dev/null; then
        expected="$(grep "och-$RID.tar.gz" "$work/SHA256SUMS" | cut -d' ' -f1)"
        actual="$(sha256sum "$work/och.tar.gz" | cut -d' ' -f1)"
        [ -n "$expected" ] && [ "$expected" = "$actual" ] \
            || die "checksum mismatch for och-$RID.tar.gz"
    fi

    tar -xzf "$work/och.tar.gz" -C "$work"
    binary="$work/och"
fi

say "Installing to $BIN_DIR"
rm -rf "$BIN_DIR"
mkdir -p "$BIN_DIR"
cp "$binary" "$BIN_DIR/och"
chmod +x "$BIN_DIR/och"

# Built-in templates belong to the binary, so let it re-extract them; user
# templates under the config directory are left alone.
rm -rf "${XDG_DATA_HOME:-$HOME/.local/share}/och/templates"
"$BIN_DIR/och" version >/dev/null

linked=0
for dir in "${XDG_BIN_HOME:-$HOME/.local/bin}" "$HOME/bin" /usr/local/bin; do
    if [ -d "$dir" ] && [ -w "$dir" ]; then
        rm -f "$dir/och"
        ln -s "$BIN_DIR/och" "$dir/och"
        say "Linked $dir/och -> $BIN_DIR/och"
        linked=1
    fi
done

if [ "$linked" -eq 0 ]; then
    say "No writable directory on PATH found."
    say "Add '$BIN_DIR' to PATH, or symlink och yourself."
fi

say ""
say "Installed $("$BIN_DIR/och" version). Try: och help"
