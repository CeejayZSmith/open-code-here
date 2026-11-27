#!/usr/bin/env bash
# Build och from this checkout and install it for local development.
#
#   scripts/dev-install.sh            # framework-dependent build (fast)
#   scripts/dev-install.sh --aot      # NativeAOT single binary (slow, release-like)
#   scripts/dev-install.sh --run      # build+install, then run `och help`
#
# Installs to $PREFIX (default: ~/.local/bin). Re-run after code changes.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

PREFIX="${PREFIX:-$HOME/.local/bin}"
MODE="jit"
RUN_AFTER=0

for arg in "$@"; do
  case "$arg" in
    --aot) MODE="aot" ;;
    --run) RUN_AFTER=1 ;;
    -h|--help) sed -n '2,9p' "$0"; exit 0 ;;
    *) echo "unknown argument: $arg" >&2; exit 2 ;;
  esac
done

command -v dotnet >/dev/null 2>&1 || { echo "dotnet SDK not found on PATH" >&2; exit 1; }

mkdir -p "$PREFIX"

if [ "$MODE" = "aot" ]; then
  echo "==> AOT publish (this can take a minute)..."
  dotnet publish src/Och.Cli/Och.Cli.csproj -c Release -r linux-x64 --self-contained \
    -p:PublishAot=true -p:StripSymbols=true -o publish/dev
  install -m 0755 publish/dev/och "$PREFIX/och"
else
  echo "==> Building (framework-dependent, fast)..."
  dotnet build src/Och.Cli/Och.Cli.csproj -c Release -o publish/dev --nologo
  # Wrap the managed dll so `och` works like a native binary.
  cat > "$PREFIX/och" <<EOF
#!/bin/sh
exec dotnet "$ROOT/publish/dev/och.dll" "\$@"
EOF
  chmod 0755 "$PREFIX/och"
fi

echo "==> Installed: $PREFIX/och"

case ":$PATH:" in
  *":$PREFIX:"*) ;;
  *)
    echo "!! $PREFIX is not on PATH. Add this to your shell rc:"
    echo "     export PATH=\"$PREFIX:\$PATH\""
    ;;
esac

if [ "$RUN_AFTER" = 1 ]; then
  echo "==> och version:"
  "$PREFIX/och" version
fi
