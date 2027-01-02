#!/usr/bin/env bash
# Installs, updates and removes the packages on a clean Debian, and prints each criterion that it proves.
# check.sh <version> <folder of the packages>. The update goes to a version made here only for it.
set -euo pipefail

version=$1 packages=$(cd "$2" && pwd)
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
work=$(mktemp -d "${TMPDIR:-/var/tmp}/openmodbus-check.XXXXXX")
trap 'rm -rf "$work"' EXIT

next="${version%.*}.$((${version##*.} + 1))"
"$here/build.sh" "$next" "$work/next" deb > "$work/build.log" 2>&1 || { cat "$work/build.log"; exit 1; }

configuration() { dotnet run "$root/packaging/configuration.cs" -- "$@"; }
mkdir -p "$work/home/.config/OpenModbus"
configuration create "$work/home/.config/OpenModbus" "$root/packaging/sample-profiles.json"
before=$(configuration show "$work/home/.config/OpenModbus" "$work/before.json")

docker run --rm --volume "$packages:/packages:ro" --volume "$work/next:/next:ro" --volume "$work/home:/home/user" \
  --volume "$here/check-installed.sh:/check.sh:ro" debian:13-slim bash /check.sh "$version" "$next" "$(id -u)" "$root"

after=$(configuration show "$work/home/.config/OpenModbus" "$work/after.json")
echo "configuration: $after"
[[ $after == "language=BrazilianPortuguese connections=1 variables=1 alerts=1" && $after == "$before" ]]
cmp "$work/before.json" "$work/after.json"
echo "REL-20 the update keeps the connections, the variables, the alerts and the language"
echo "REL-21 removing the package keeps the configuration"
