#!/usr/bin/env bash
# Builds Strategic Commander and installs it for the current user.
# Only the device permissions need administrator rights, and sudo asks for those.
#
#   ./packaging/linux/install.sh              install or update
#   ./packaging/linux/install.sh --uninstall  remove everything except profiles
set -euo pipefail

here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
project="$here/../../src/StratComm.Linux"
data="${XDG_DATA_HOME:-$HOME/.local/share}"
app="$data/strategic-commander"
launcher="$data/applications/strategic-commander.desktop"
icon="$data/icons/hicolor/256x256/apps/strategic-commander.png"
command="$HOME/.local/bin/strategic-commander"
autostart="${XDG_CONFIG_HOME:-$HOME/.config}/autostart/strategic-commander.desktop"
rules=/etc/udev/rules.d/60-strategic-commander.rules
modules=/etc/modules-load.d/strategic-commander.conf

fail() { echo "$*" >&2; exit 1; }

[[ $EUID -ne 0 ]] || fail "Run this as yourself, not as root. It uses sudo where it needs to."

if [[ ${1:-} == --uninstall ]]; then
    rm -rf "$app"
    rm -f "$launcher" "$icon" "$command" "$autostart"
    if [[ -e $rules || -e $modules ]]; then
        sudo rm -f "$rules" "$modules"
        sudo udevadm control --reload
    fi
    echo "Removed. Your profiles are still in ${XDG_CONFIG_HOME:-$HOME/.config}/OpenStrategicCommander."
    exit
fi
[[ $# -eq 0 ]] || fail "Unknown option: $1"

case $(uname -m) in
    x86_64) runtime=linux-x64 ;;
    aarch64) runtime=linux-arm64 ;;
    *) fail "Only 64-bit x86 and ARM computers are supported." ;;
esac

if ! command -v dotnet >/dev/null || [[ $(dotnet --version 2>/dev/null | cut -d. -f1) -lt 10 ]]; then
    fail "The .NET SDK, version 10 or later, is needed to build the app.
  Arch, CachyOS:   sudo pacman -S dotnet-sdk
  Fedora:          sudo dnf install dotnet-sdk-10.0
  Debian, Ubuntu:  sudo apt install dotnet-sdk-10.0
  Others:          https://dotnet.microsoft.com/download"
fi

echo "Building..."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 AVALONIA_TELEMETRY_OPTOUT=1
mkdir -p "$data"
new=$(mktemp -d "$data/strategic-commander.XXXXXX")
trap 'rm -rf "$new"' EXIT
# The .NET runtime is included, so system updates to .NET cannot break the app.
dotnet publish "$project" -c Release -r "$runtime" --self-contained -o "$new" -v quiet
chmod 755 "$new"
rm -rf "$app"
mv "$new" "$app"

mkdir -p "$(dirname "$launcher")" "$(dirname "$icon")" "$(dirname "$command")"
cp "$project/strategic-commander.png" "$icon"
ln -sf "$app/strategic-commander" "$command"
cat > "$launcher" <<EOF
[Desktop Entry]
Type=Application
Name=Strategic Commander
Comment=Set up a Microsoft SideWinder Strategic Commander
Exec="$app/strategic-commander"
Icon=strategic-commander
Categories=Settings;HardwareSettings;
Terminal=false
EOF

if ! cmp -s "$here/60-strategic-commander.rules" "$rules" || [[ ! -e $modules ]]; then
    echo "Setting up device permissions. This needs your password."
    sudo install -Dm644 "$here/60-strategic-commander.rules" "$rules"
    echo uinput | sudo install -Dm644 /dev/stdin "$modules"
    sudo modprobe uinput
    sudo udevadm control --reload
    sudo udevadm trigger --subsystem-match=hidraw
    sudo udevadm trigger --subsystem-match=misc --sysname-match=uinput
fi

echo "Installed. Open Strategic Commander from your applications menu, or run $command"
if pgrep -x strategic-comm >/dev/null; then
    echo "The old version is still running. Exit it from its tray icon, then open the app again."
fi
