#!/bin/sh
# Builds OpenCodeHere for installation. Produces a self-contained NativeAOT
# binary in ./publish, which install.sh copies from. Linux x86_64 only.
set -eu

cd "$(dirname "$0")"

rm -rf publish
exec dotnet publish src/OpenCodeHere.Application/OpenCodeHere.Application.csproj \
    -c Release -r linux-x64 --self-contained \
    -p:PublishAot=true -p:StripSymbols=true -o publish
