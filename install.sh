#!/bin/sh
# Convenience installer. Delegates to bin/och-install.
#
# Usage: ./install.sh [--no-pull] [--modify-path] [--prefix DIR]
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
exec "$here/bin/och-install" "$@"
