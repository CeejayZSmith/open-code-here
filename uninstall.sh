#!/bin/sh
# Removes what install.sh installed. User data (~/.config/och, ~/.local/share/och)
# is left untouched; delete those yourself if you want a clean slate.
set -eu

PREFIX="${OCH_PREFIX:-${XDG_DATA_HOME:-$HOME/.local/share}/och}"
BIN_DIR="$PREFIX/bin"

say() { printf '%s\n' "$*"; }

for dir in "${XDG_BIN_HOME:-$HOME/.local/bin}" "$HOME/bin" /usr/local/bin; do
    link="$dir/och"
    if [ -L "$link" ] && [ "$(readlink "$link")" = "$BIN_DIR/och-launcher" ]; then
        rm -f "$link"
        say "Removed $link"
    fi
done

if [ -d "$BIN_DIR" ]; then
    rm -rf "$BIN_DIR"
    say "Removed $BIN_DIR"
fi

# Drop the now-empty parent if we created it and nothing else lives there.
if [ -d "$PREFIX" ] && [ -z "$(ls -A "$PREFIX")" ]; then
    rmdir "$PREFIX"
fi

say ""
say "Uninstalled. User config and data under ~/.config/och and ~/.local/share/och were kept."
