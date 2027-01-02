#!/usr/bin/env bash
# Creates the installer for Windows x64: build.sh <version> [<folder of the packages>] [<compression>]
# On Windows it uses the installed Inno Setup, and on the others the one of a container.
set -euo pipefail

version=$1
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
mkdir -p "${2:-$root/artifacts/packages}"
out=$(cd "${2:-$root/artifacts/packages}" && pwd)
work="$root/artifacts/windows-$version"
trap 'rm -rf "$work"' EXIT

"$root/packaging/publish.sh" win-x64 "$version" "$work"
options=("/Q" "/DVersion=$version" "/DCompression=${3:-lzma2/max}")
if [[ ${OS:-} == Windows_NT ]]; then
  # Git Bash would take each option for a path.
  MSYS2_ARG_CONV_EXCL='*' "/c/Program Files (x86)/Inno Setup 6/ISCC.exe" "${options[@]}" \
    "/DSource=$(cygpath -w "$work")" "/O$(cygpath -w "$out")" "$(cygpath -w "$here/openmodbus.iss")"
else
  compiled=$(mktemp -d "${TMPDIR:-/var/tmp}/openmodbus.XXXXXX")
  trap 'rm -rf "$work" "$compiled"' EXIT
  # The user of the container is another one.
  chmod 777 "$compiled"
  docker run --rm --volume "$root:/work:ro" --volume "$compiled:/out" amake/innosetup@sha256:26a5d82c288fb243aacb5919e528fe3a35a11ec510cbcd79131b32d2c28a2d19 "${options[@]}" \
    "/DSource=Z:\\work\\artifacts\\windows-$version" '/OZ:\out' packaging/windows/openmodbus.iss
  cp "$compiled"/*.exe "$out/"
fi
ls -l "$out/OpenModbus-$version-x64-setup.exe"
