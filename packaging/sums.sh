#!/usr/bin/env bash
# Writes the SHA-256 sums of exactly the three packages of a version: sums.sh <version> <folder>
set -euo pipefail

version=$1
cd "$2"
packages=("OpenModbus-$version-x64-setup.exe" "OpenModbus-$version-x86_64.AppImage" "openmodbus_${version}_amd64.deb")
found=$(find . -type f ! -name SHA256SUMS.txt | wc -l)
if [[ $found != "${#packages[@]}" ]]; then
  echo "Expected the ${#packages[@]} packages of $version, and found $found files" >&2
  exit 1
fi
sha256sum -- "${packages[@]}" > SHA256SUMS.txt
cat SHA256SUMS.txt
