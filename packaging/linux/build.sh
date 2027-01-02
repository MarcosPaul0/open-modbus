#!/usr/bin/env bash
# Creates the two packages for Linux x64: build.sh <version> [<folder of the packages>] [deb]
set -euo pipefail

version=$1
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
out=$(mkdir -p "${2:-$root/artifacts/packages}" && cd "${2:-$root/artifacts/packages}" && pwd)
tools="$root/artifacts/tools"
work=$(mktemp -d "${TMPDIR:-/var/tmp}/openmodbus.XXXXXX")
trap 'rm -rf "$work"' EXIT

# What goes inside of every AppImage is verified, and always the same.
tool() {
  local file="$tools/$1" address=$2 sum=$3
  mkdir -p "$tools"
  if ! echo "$sum  $file" | sha256sum --check --status 2>/dev/null; then
    curl --fail --silent --show-error --location --retry 3 --output "$file" "$address"
    echo "$sum  $file" | sha256sum --check --quiet
  fi
  chmod +x "$file"
}
tool appimagetool https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0
tool runtime https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64 2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d

"$root/packaging/publish.sh" linux-x64 "$version" "$work/app"
chmod -R u=rwX,go=rX "$work/app"
chmod 755 "$work/app/OpenModbus.Desktop"

deb="$work/deb"
install -d "$deb/usr/lib" "$deb/usr/bin" "$deb/DEBIAN"
cp -r "$work/app" "$deb/usr/lib/openmodbus"
ln -s ../lib/openmodbus/OpenModbus.Desktop "$deb/usr/bin/openmodbus"
install -Dm644 "$here/openmodbus.desktop" "$deb/usr/share/applications/openmodbus.desktop"
install -Dm644 "$here/openmodbus.png" "$deb/usr/share/icons/hicolor/256x256/apps/openmodbus.png"
install -Dm644 "$work/app/LICENSE.txt" "$deb/usr/share/doc/openmodbus/copyright"
install -m755 "$here/postinst" "$deb/DEBIAN/postinst"
sed -e "s/@VERSION@/$version/" -e "s/@SIZE@/$(du -sk "$deb/usr" | cut -f1)/" "$here/control" > "$deb/DEBIAN/control"
chmod -R go-w "$deb"
dpkg-deb --root-owner-group --build "$deb" "$out/openmodbus_${version}_amd64.deb" > /dev/null

# The check of an update needs nothing else.
[[ ${3:-} != deb ]] || exit 0

image="$work/image"
install -d "$image/usr/lib"
cp -r "$work/app" "$image/usr/lib/openmodbus"
ln -s usr/lib/openmodbus/OpenModbus.Desktop "$image/AppRun"
cp "$here/openmodbus.desktop" "$here/openmodbus.png" "$image/"
# It may run where there is no FUSE, as in a container.
ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$tools/appimagetool" --no-appstream --runtime-file "$tools/runtime" \
  "$image" "$out/OpenModbus-$version-x86_64.AppImage" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
ls -l "$out"/*"$version"*
