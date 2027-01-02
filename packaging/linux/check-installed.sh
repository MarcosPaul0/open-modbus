#!/usr/bin/env bash
# The part of check.sh that runs inside the container: <version> <next version> <user ID> <folder that built them>
set -euo pipefail

version=$1 next=$2 user=$3 builder=$4
app=/usr/lib/openmodbus
fail() { echo "FAILED: $*" >&2; cat /tmp/app.log >&2 || true; exit 1; }
# The process of the background is the application itself.
start() {
  (exec setpriv --reuid "$user" --regid "$user" --clear-groups env HOME=/home/user DISPLAY=:9 LANG=C.UTF-8 "$@") > /tmp/app.log 2>&1 &
  pid=$!
}
until_window() {
  for _ in $(seq 150); do
    DISPLAY=:9 xdotool search --onlyvisible --name OpenModbus > /dev/null 2>&1 && return
    kill -0 "$pid" 2> /dev/null || fail "the application ended"
    sleep 0.2
  done
  fail "no window after 30 s"
}
stop() { pkill -KILL -u "$user" || true; wait "$pid" 2> /dev/null || true; }
# A number in the resources of the assembly, as Windows stores it.
has_version() { python3 - "$1" "$2" <<< 'import sys; sys.exit(0 if (sys.argv[2] + ".0").encode("utf-16-le") in open(sys.argv[1], "rb").read() else 1)'; }

deb=/packages/openmodbus_${version}_amd64.deb image=/packages/OpenModbus-$version-x86_64.AppImage
[[ -f $deb && -x $image ]] || fail "a package is missing"
echo "REL-01 the AppImage and the .deb of version $version exist"

export DEBIAN_FRONTEND=noninteractive
apt-get update -qq
apt-get install -qq --no-install-recommends "$deb" xvfb xauth xdotool procps desktop-file-utils python3-minimal > /tmp/apt.log 2>&1 || { cat /tmp/apt.log; exit 1; }
! command -v dotnet > /dev/null || fail ".NET is installed"
Xvfb :9 -screen 0 1280x800x24 > /dev/null 2>&1 &
sleep 1

start openmodbus
until_window
[[ $(setpriv --reuid "$user" --regid "$user" --clear-groups readlink "/proc/$pid/exe") == "$app/OpenModbus.Desktop" ]] || fail "another program is running"
echo "REL-02 the .deb opens its window without .NET"

desktop-file-validate /usr/share/applications/openmodbus.desktop
[[ -f /usr/share/icons/hicolor/256x256/apps/openmodbus.png && -x $(command -v "$(sed -n 's/^Exec=//p' /usr/share/applications/openmodbus.desktop)") ]] || fail "the menu entry leads nowhere"
echo "REL-04 the menu has OpenModbus, its icon and its program"

has_version $app/OpenModbus.Desktop.dll "$version" || fail "the program has another version"
[[ $(dpkg-query -W -f '${Version}' openmodbus) == "$version" ]] || fail "the package has another version"
echo "REL-05 the program and the package have version $version"

unexpected=$(find $app \( -name '*.pdb' -o -name '*.log' -o -name '*.db*' -o -name '*.json' ! -name 'OpenModbus.Desktop.*.json' \))
[[ -z $unexpected ]] || fail "unexpected files: $unexpected"
! grep -rlF -e "$builder" $app || fail "a file tells the folder that built it"
grep -q "MIT License" $app/LICENSE.txt && grep -q "^FluentModbus " $app/THIRD-PARTY-NOTICES.txt && grep -q "^microsoft.netcore.app" -i $app/THIRD-PARTY-NOTICES.txt || fail "a license is missing"
echo "REL-06 the package has the application, its license and its notices only"

message=$(apt-get install -qq "/next/openmodbus_${next}_amd64.deb" 2>&1)
[[ $message == *"the new version is used from the next start"* ]] || fail "nothing told about the next start: $message"
sleep 2
kill -0 "$pid" 2> /dev/null || fail "the update ended the application"
echo "REL-23 the update leaves the application running and tells when the new version is used"

stop
has_version $app/OpenModbus.Desktop.dll "$next" || fail "the new version is not there"
start "$app/OpenModbus.Desktop" --started-by-system
until_running() { for _ in $(seq 25); do kill -0 "$pid" 2> /dev/null || fail "it ended"; sleep 0.2; done; }
until_running
echo "REL-07 the installed application starts as the session starts it"
stop

start openmodbus
until_window
stop

apt-get purge -qq openmodbus > /dev/null 2>&1
[[ ! -e $app && ! -e /usr/bin/openmodbus ]] || fail "the removal left the program"

start "$image" --appimage-extract-and-run
until_window
echo "REL-02 the AppImage opens its window without .NET"
stop
