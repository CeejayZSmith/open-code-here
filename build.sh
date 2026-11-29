#!/bin/sh
# Builds OpenCodeHere for installation. Produces a self-contained NativeAOT
# binary in ./publish, which install.sh copies from.
set -eu

cd "$(dirname "$0")"

rm -rf publish
exec dotnet publish src/OpenCodeHere.Application/OpenCodeHere.Application.csproj \
    -c Release -r "$(uname -m | sed 's/x86_64/linux-x64/; s/aarch64/linux-arm64/')" \
    --self-contained -p:PublishAot=true -p:StripSymbols=true -o publish
