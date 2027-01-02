#!/usr/bin/env bash
# Installs, updates and removes the installer, and prints each criterion that it proves.
# check.sh <version> <folder of the packages>. On Windows it uses this computer, which must not have OpenModbus,
# and on the others a container with Wine.
set -euo pipefail

version=$1 packages=$(cd "$2" && pwd)
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
# Git Bash has no /var/tmp.
if [[ ${OS:-} == Windows_NT ]]; then temporary=/tmp; else temporary=${TMPDIR:-/var/tmp}; fi
work=$(mktemp -d "$temporary/openmodbus-check.XXXXXX")
trap 'rm -rf "$work"' EXIT

next="${version%.*}.$((${version##*.} + 1))"
container=""
if [[ ${OS:-} != Windows_NT ]]; then
  docker build --quiet --tag openmodbus-wine - < "$here/wine.Dockerfile" > "$work/wine.log" 2>&1 &
  container=$!
fi
"$here/build.sh" "$next" "$work/next" lzma2/fast > "$work/build.log" 2>&1 || { cat "$work/build.log"; exit 1; }
[[ -z $container ]] || wait "$container" || { cat "$work/wine.log"; exit 1; }

configuration() { dotnet run "$root/packaging/configuration.cs" -- "$@"; }
native() { if [[ ${OS:-} == Windows_NT ]]; then cygpath -m "$1"; else echo "$1"; fi; }
mkdir -p "$work/configuration"
configuration create "$(native "$work/configuration")" "$(native "$root/packaging/sample-profiles.json")"
before=$(configuration show "$(native "$work/configuration")" "$(native "$work/before.json")")

if [[ ${OS:-} == Windows_NT ]]; then
  "$here/check-installed.sh" "$version" "$next" "$packages" "$work/next" "$work/configuration"
else
  chmod -R a+rwX "$work"
  docker run --rm --volume "$packages:/packages:ro" --volume "$work:/work" --volume "$here/check-installed.sh:/check.sh:ro" \
    openmodbus-wine bash /check.sh "$version" "$next" /packages /work/next /work/configuration
fi

after=$(configuration show "$(native "$work/configuration")" "$(native "$work/after.json")")
echo "configuration: $after"
[[ $after == "language=BrazilianPortuguese connections=1 variables=1 alerts=1"* && $after == "$before" ]]
cmp "$work/before.json" "$work/after.json"
echo "REL-20 the update keeps the connections, the variables, the alerts and the language"
echo "REL-21 the removal keeps the configuration"
