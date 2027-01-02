#!/usr/bin/env bash
# The part of check.sh that installs, on Windows or under Wine:
# <version> <next version> <folder of the packages> <folder of the next one> <configuration to use, and to bring back>
set -euo pipefail

version=$1 next=$2 packages=$3 updates=$4 configuration=$5
export MSYS2_ARG_CONV_EXCL='*'
fail() { echo "FAILED: $*" >&2; cat "$log" >&2 2> /dev/null || true; exit 1; }
log=$(mktemp -d)/app.log

if [[ ${OS:-} == Windows_NT ]]; then
  run() { "$@"; }
  unix() { cygpath -u "$1"; }
  windows() { cygpath -w "$1"; }
  has_window() { powershell -NoProfile -Command "if (-not (Get-Process OpenModbus.Desktop -ErrorAction Ignore | Where-Object MainWindowTitle -like '*OpenModbus*')) { exit 1 }"; }
else
  run() { wine "$@"; }
  unix() { winepath -u "$1"; }
  windows() { winepath -w "$1"; }
  has_window() { xdotool search --onlyvisible --name OpenModbus > /dev/null 2>&1; }
  rm -f /tmp/.X*-lock
  Xvfb :9 -screen 0 1280x800x24 > /dev/null 2>&1 &
  export DISPLAY=:9
  sleep 1
fi

folder_of() { unix "$(run cmd /c "echo %$1%" 2> /dev/null | tr -d '\r\n')"; }
local_data=$(folder_of LOCALAPPDATA) roaming=$(folder_of APPDATA)
app="$local_data/Programs/OpenModbus" program="$local_data/Programs/OpenModbus/OpenModbus.Desktop.exe" mine="$roaming/OpenModbus"
[[ ! -e $app && ! -e $mine ]] || fail "this computer already has OpenModbus"

run_key='HKCU\Software\Microsoft\Windows\CurrentVersion\Run'
uninstall_key='HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6B0E5E2B-6C0B-4B6B-9C1E-3F0B6E0D7A51}_is1'
value_of() { run reg query "$1" /v "$2" 2> /dev/null | tr -d '\r' | sed -n 's/^.*REG_SZ *//p'; }
is_running() { run tasklist 2> /dev/null | grep -i 'OpenModbus.Desktop' > /dev/null; }
start() { run "$program" "$@" > "$log" 2>&1 & }
until_window() {
  for _ in $(seq 120); do has_window && return; sleep 0.5; done
  fail "no window after 60 s"
}
stop() {
  run taskkill /F /IM OpenModbus.Desktop.exe > /dev/null 2>&1 || true
  for _ in $(seq 40); do is_running || return 0; sleep 0.25; done
  fail "the application does not end"
}
setup() { run "$1" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART "/LANG=$2" "/LOG=$(windows "$log.setup")"; }

installer="$packages/OpenModbus-$version-x64-setup.exe" update="$updates/OpenModbus-$next-x64-setup.exe"
[[ -f $installer ]] || fail "the installer is missing"
echo "REL-01 the installer of version $version exists"

setup "$installer" en || fail "the installation failed: $(cat "$log.setup")"
[[ -f $program && -f "$roaming/Microsoft/Windows/Start Menu/Programs/OpenModbus.lnk" ]] || fail "the Start menu has no OpenModbus"
[[ $(value_of "$uninstall_key" DisplayName) == OpenModbus ]] || fail "the list of applications has no OpenModbus"
grep -q "Administrative install mode: No" "$log.setup" || fail "it was installed for every user"
echo "REL-03 it is installed for the current user, in the Start menu and in the list of applications"

[[ $(value_of "$uninstall_key" DisplayVersion) == "$version" ]] || fail "the list of applications has another version"
same_program=$(sha256sum < "$program")
echo "REL-05 the installed application has version $version"

unexpected=$(find "$app" \( -name '*.pdb' -o -name '*.log' -o -name '*.db*' -o -name '*.json' ! -name 'OpenModbus.Desktop.*.json' \))
[[ -z $unexpected ]] || fail "unexpected files: $unexpected"
grep -q "MIT License" "$app/LICENSE.txt" && grep -q "^FluentModbus " "$app/THIRD-PARTY-NOTICES.txt" || fail "a license is missing"
echo "REL-06 the installer has the application, its license and its notices only"

mkdir -p "$mine" && cp "$configuration"/* "$mine/"
start
until_window
echo "REL-02 the installed application opens its window without .NET"

if setup "$update" ptbr; then fail "it was updated while it was running"; fi
grep -q "detectou que o OpenModbus está atualmente em execução\|OpenModbus está.*execu" "$log.setup" || fail "it did not ask for the exit: $(cat "$log.setup")"
if run "$app/unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART; then fail "it was removed while it was running"; fi
[[ $(sha256sum < "$program") == "$same_program" && $(value_of "$uninstall_key" DisplayVersion) == "$version" ]] || fail "a file changed while it was running"
is_running || fail "the installer ended the application"
echo "REL-22 while it runs, the installer and the removal ask for its exit and change nothing"
echo "REL-03 the installer speaks Portuguese too"
stop

setup "$update" en || fail "the update failed: $(cat "$log.setup")"
[[ $(value_of "$uninstall_key" DisplayVersion) == "$next" ]] || fail "it was not updated"
run reg add "$run_key" /v OpenModbus /t REG_SZ /d "\"$(windows "$program")\" --started-by-system" /f > /dev/null
start --started-by-system
for _ in $(seq 40); do is_running && break; sleep 0.25; done
sleep 5
is_running || fail "it does not start with the session"
echo "REL-07 the installed application starts as the session starts it"
stop
start
until_window
stop

run "$app/unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART || fail "the removal failed"
for _ in $(seq 40); do [[ -e $program ]] || break; sleep 0.25; done
[[ ! -e $program && ! -e "$roaming/Microsoft/Windows/Start Menu/Programs/OpenModbus.lnk" ]] || fail "the removal left the program"
[[ -z $(value_of "$run_key" OpenModbus) ]] || fail "the removal left the start with the system"
echo "REL-24 the removal also removes the start with the system"
# Only what is still there comes back, so that a lost file is missed.
rm -f "$configuration"/*.*
cp "$mine"/*.* "$configuration/"
