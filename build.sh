#!/bin/sh
# Builds OpenCodeHere for installation. Output lands in ./publish, which
# install.sh copies from.
set -eu

cd "$(dirname "$0")"

rm -rf publish
exec dotnet publish src/OpenCodeHere.Application -c Release -o publish
