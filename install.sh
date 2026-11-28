#!/bin/sh
# Installs OpenCodeHere (`och`) from a published build.
#
#   ./install.sh
#
# Expects `./build.sh` to have run first. The program is copied to
# $XDG_DATA_HOME/och/bin and symlinked into every user bin directory on PATH.
set -eu

PREFIX="${OCH_PREFIX:-${XDG_DATA_HOME:-$HOME/.local/share}/och}"
BIN_DIR="$PREFIX/bin"
PUBLISH="$(cd "$(dirname "$0")" && pwd)/publish"

if [ ! -f "$PUBLISH/och.dll" ]; then
    echo "install.sh: no build found in $PUBLISH" >&2
    echo "install.sh: run ./build.sh first" >&2
    exit 1
fi

if ! command -v docker >/dev/null 2>&1; then
    echo "install.sh: warning: docker is not on PATH; och needs it to run" >&2
fi

say() { printf '%s\n' "$*"; }

say "Installing to $BIN_DIR"
rm -rf "$BIN_DIR"
mkdir -p "$BIN_DIR"
cp -R "$PUBLISH"/. "$BIN_DIR"/
chmod +x "$BIN_DIR/och"

# A small wrapper so the install does not depend on the assembly name.
cat > "$BIN_DIR/och-launcher" <<EOF
#!/bin/sh
exec dotnet "$BIN_DIR/och.dll" "\$@"
EOF
chmod +x "$BIN_DIR/och-launcher"

# Built-in templates belong to the binary, not the user. Drop and re-extract
# them so an upgrade always ships the current set. User templates live under
# the config dir and are left alone.
TEMPLATES="${XDG_DATA_HOME:-$HOME/.local/share}/och/templates"
rm -rf "$TEMPLATES"
"$BIN_DIR/och-launcher" version >/dev/null
say "Installed built-in templates into $TEMPLATES"

linked=0
for dir in "${XDG_BIN_HOME:-$HOME/.local/bin}" "$HOME/bin" /usr/local/bin; do
    if [ -d "$dir" ] && [ -w "$dir" ]; then
        link="$dir/och"
        rm -f "$link"
        ln -s "$BIN_DIR/och-launcher" "$link"
        say "Linked $link -> $BIN_DIR/och-launcher"
        linked=1
    fi
done

if [ "$linked" -eq 0 ]; then
    say "No writable directory on PATH found."
    say "Add '$BIN_DIR' to PATH, or symlink och-launcher into a bin directory yourself."
fi

say ""
say "Installed. Try: och help"
