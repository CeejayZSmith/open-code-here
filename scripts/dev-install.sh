#!/usr/bin/env bash
# Build och from this checkout and install it as `ochdev` for local development.
#
#   scripts/dev-install.sh            # framework-dependent build (fast)
#   scripts/dev-install.sh --aot      # NativeAOT single binary (slow, release-like)
#   scripts/dev-install.sh --run      # build+install, then run `ochdev version`
#
# Installs to $PREFIX (default: ~/.local/bin). Re-run after code changes.
# The binary is named `ochdev` so it never clobbers an installed `och` — you can
# keep using a stable `och` while developing `ochdev`.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

PREFIX="${PREFIX:-$HOME/.local/bin}"
MODE="jit"
RUN_AFTER=0
BIN="ochdev"

for arg in "$@"; do
  case "$arg" in
    --aot) MODE="aot" ;;
    --run) RUN_AFTER=1 ;;
    -h|--help) sed -n '2,12p' "$0"; exit 0 ;;
    *) echo "unknown argument: $arg" >&2; exit 2 ;;
  esac
done

command -v dotnet >/dev/null 2>&1 || { echo "dotnet SDK not found on PATH" >&2; exit 1; }

mkdir -p "$PREFIX"

if [ "$MODE" = "aot" ]; then
  echo "==> AOT publish (this can take a minute)..."
  dotnet publish src/Och.Cli/Och.Cli.csproj -c Release -r linux-x64 --self-contained \
    -p:PublishAot=true -p:StripSymbols=true -o publish/dev
  install -m 0755 publish/dev/och "$PREFIX/$BIN"
else
  echo "==> Building (framework-dependent, fast)..."
  dotnet build src/Och.Cli/Och.Cli.csproj -c Release -o publish/dev --nologo
  # Wrap the managed dll so `ochdev` works like a native binary.
  cat > "$PREFIX/$BIN" <<EOF
#!/bin/sh
exec dotnet "$ROOT/publish/dev/och.dll" "\$@"
EOF
  chmod 0755 "$PREFIX/$BIN"
fi

echo "==> Installed: $PREFIX/$BIN"

case ":$PATH:" in
  *":$PREFIX:"*) ;;
  *)
    echo "!! $PREFIX is not on PATH. Add this to your shell rc:"
    echo "     export PATH=\"$PREFIX:\$PATH\""
    ;;
esac

if [ "$RUN_AFTER" = 1 ]; then
  echo "==> $BIN version:"
  "$PREFIX/$BIN" version
fi
