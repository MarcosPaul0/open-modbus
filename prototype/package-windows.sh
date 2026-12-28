#!/usr/bin/env bash
# Builds artifacts/platform-prototype-win-x64.zip, which runs on Windows without .NET installed.
set -euo pipefail
cd "$(dirname "$0")/.."

name=platform-prototype-win-x64
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT

dotnet publish prototype/PlatformPrototype/PlatformPrototype.csproj \
    -c Release -r win-x64 --self-contained -p:DebugType=none -o "$out/$name"
cp prototype/LEIA-ME.txt "$out/$name/"

mkdir -p artifacts
rm -f "artifacts/$name.zip"
(cd "$out" && zip -qr "$OLDPWD/artifacts/$name.zip" "$name")
echo "artifacts/$name.zip"
