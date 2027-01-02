#!/usr/bin/env bash
# Publishes the application with its own .NET: publish.sh <linux-x64|win-x64> <version> <folder>
set -euo pipefail

rid=$1 version=$2 folder=$3
root=$(cd "$(dirname "$0")/.." && pwd)
python=$(command -v python3 || command -v python)

rm -rf "$folder"
# No symbols, and no path of this computer inside the files.
dotnet publish "$root/src/OpenModbus.Desktop" -c Release -r "$rid" --self-contained -o "$folder" \
  -p:Version="$version" -p:DebugType=none -p:ContinuousIntegrationBuild=true -p:PathMap="$root=/_"
find "$folder" \( -name '*.pdb' -o -name 'createdump*' \) -delete
"$python" "$root/packaging/notices.py" "$folder" "$root/src/OpenModbus.Desktop/obj/project.assets.json" "$rid"
