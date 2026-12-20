#!/usr/bin/env bash
# PhoneBox installer for Linux and macOS.
#
#   ./scripts/install.sh                 # build and install the agent, then start it
#   ./scripts/install.sh --autostart     # ... and start it at login (systemd user service / launchd agent)
#   ./scripts/install.sh --apk           # ... and install the panel app on the connected phone
#   ./scripts/install.sh --serial <id>   # pick the phone when several devices are connected
#   ./scripts/install.sh --self-contained  # the agent carries its own .NET runtime (chosen anyway when this computer
#                                          # has no ASP.NET Core 10 runtime, e.g. after a rolling distro moved to .NET 11)
#
# Needs the .NET 10 SDK or newer (https://dotnet.microsoft.com/download) and adb:
#   Ubuntu/Debian: sudo apt install adb       Fedora: sudo dnf install android-tools       macOS: brew install android-platform-tools
# Optional, for more widgets on Linux: playerctl (now playing), wireplumber or pulseaudio-utils (volume), xprintidle (X11)
# or swayidle (Wayland outside GNOME) for the idle time.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
autostart=0; apk=0; serial=""; self_contained=0
while [ $# -gt 0 ]; do
  case "$1" in
    --autostart) autostart=1 ;;
    --apk) apk=1 ;;
    --self-contained) self_contained=1 ;;
    --serial)
      if [[ $# -lt 2 || -z $2 || $2 == -* ]]; then
        echo "--serial needs a value" >&2
        exit 2
      fi
      serial="$2"
      shift
      ;;
    -h|--help) sed -n '2,14p' "$0"; exit 0 ;;
    *) echo "unknown option: $1" >&2; exit 2 ;;
  esac
  shift
done

case "$(uname -s)" in
  Linux) os=linux ;;
  Darwin) os=osx ;;
  *) echo "Unsupported system: $(uname -s). On Windows use scripts/install.ps1." >&2; exit 1 ;;
esac
case "$(uname -m)" in
  x86_64|amd64) arch=x64 ;;
  arm64|aarch64) arch=arm64 ;;
  *) echo "Unsupported CPU: $(uname -m)" >&2; exit 1 ;;
esac
rid="$os-$arch"

command -v dotnet >/dev/null || { echo ".NET 10 SDK (or newer) is required: https://dotnet.microsoft.com/download" >&2; exit 1; }

# The agent is built for .NET 10. Against this computer's runtime it stays small and gets that runtime's fixes, but it
# cannot start without the ASP.NET Core 10 runtime: a newer SDK alone (a rolling distribution that moved on to .NET 11)
# still builds it, and the agent would then fail at every start. So without that runtime it carries its own. The list is
# read whole first: grep -q stops reading early, and with pipefail dotnet's broken pipe would fail the check.
runtimes="$(dotnet --list-runtimes 2>/dev/null || true)"
case "$runtimes" in
  *"Microsoft.AspNetCore.App 10."*) ;;
  *)
    if [ "$self_contained" = 0 ]; then
      echo "==> No ASP.NET Core 10 runtime on this computer: the agent carries its own"
      self_contained=1
    fi
    ;;
esac

# the service files below need DOTNET_ROOT; Homebrew keeps the runtime in libexec, not next to the dotnet link
if [ -z "${DOTNET_ROOT:-}" ]; then
  if command -v brew >/dev/null && [ -d "$(brew --prefix dotnet 2>/dev/null)/libexec" ]; then
    export DOTNET_ROOT="$(brew --prefix dotnet)/libexec"
  else
    export DOTNET_ROOT="$(dirname "$(readlink -f "$(command -v dotnet)" 2>/dev/null || command -v dotnet)")"
  fi
fi

echo "==> Building the agent ($rid)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
if [ "$self_contained" = 1 ]; then contained=true; else contained=false; fi
dotnet publish "$root/agent/PhoneBox.Agent" -c Release -f net10.0 -r "$rid" --self-contained "$contained" -o "$tmp" --nologo -v q
app="$("$tmp/PhoneBoxAgent" --print-install-dir)"

systemd_quote() {
  printf '"%s"' "$(printf '%s' "$1" | sed -e 's/\\/\\\\/g' -e 's/"/\\"/g' -e 's/%/%%/g')"
}

xml_escape() { printf '%s' "$1" | sed -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g'; }

if [ "$autostart" = 1 ] && [ "$os" = linux ]; then
  case "$app$DOTNET_ROOT${XDG_DATA_HOME:-}${XDG_CONFIG_HOME:-}" in
    *'$'*|*'
'*) echo 'The install or settings path is unsuitable for systemd autostart.' >&2; exit 1 ;;
  esac
  case "$app" in
    *'"'*|*"'"*|*[\\]*) echo 'The install path is unsuitable for systemd autostart.' >&2; exit 1 ;;
  esac
fi

echo "==> Stopping a running agent"
if [ "$os" = linux ] && command -v systemctl >/dev/null; then systemctl --user stop phonebox.service 2>/dev/null || true; fi
if [ "$os" = osx ]; then launchctl unload "$HOME/Library/LaunchAgents/net.oxog.phonebox.agent.plist" 2>/dev/null || true; fi
pkill -x PhoneBoxAgent 2>/dev/null || true
sleep 0.5

echo "==> Installing to $app"
mkdir -p "$app"
# An agent that carried its own runtime leaves it here, and the launcher picks a runtime next to it before the
# computer's: going back to one built against the computer's runtime (ASP.NET Core 10 installed since), that old
# runtime's files go. Only those, and only the ones the new build lacks: anything else put here (a scrcpy-server) stays.
if [ "$self_contained" = 0 ] && { [ -e "$app/libhostfxr.so" ] || [ -e "$app/libhostfxr.dylib" ]; }; then
  echo "==> Removing the .NET runtime the previous agent carried"
  for old in "$app"/*; do
    name="$(basename "$old")"
    { [ -f "$old" ] && [ ! -e "$tmp/$name" ]; } || continue
    case "$name" in
      lib*.so|lib*.dylib|System.*.dll|Microsoft.*.dll|mscorlib.dll|netstandard.dll|WindowsBase.dll|createdump) rm -f "$old" ;;
    esac
  done
fi
cp -R "$tmp/." "$app/"
chmod +x "$app/PhoneBoxAgent"
if [ "$os" = osx ]; then codesign --force --deep --sign - "$app/PhoneBoxAgent" >/dev/null 2>&1 || true; fi # macOS refuses unsigned binaries it has quarantined

if [ "$autostart" = 1 ]; then
  if [ "$os" = linux ]; then
    echo "==> Adding a systemd user service (starts at login)"
    unit="$HOME/.config/systemd/user/phonebox.service"
    mkdir -p "$(dirname "$unit")"
    env_lines=""
    for name in DOTNET_ROOT XDG_DATA_HOME XDG_CONFIG_HOME; do
      if [ -n "${!name:-}" ]; then
        env_lines="${env_lines}Environment=$(systemd_quote "$name=${!name}")
"
      fi
    done
    cat > "$unit" <<EOF
[Unit]
Description=PhoneBox agent (desk panel for an Android phone)
After=graphical-session.target

[Service]
ExecStart=$(systemd_quote "$app/PhoneBoxAgent")
Restart=on-failure
RestartSec=5
${env_lines}

[Install]
WantedBy=default.target
EOF
    systemctl --user daemon-reload
    systemctl --user enable --now phonebox.service
  else
    echo "==> Adding a launchd agent (starts at login)"
    plist="$HOME/Library/LaunchAgents/net.oxog.phonebox.agent.plist"
    mkdir -p "$(dirname "$plist")"
    rm -f "$(dirname "$plist")/net.oxog.phonebox.app.plist"   # PhoneBox.app's "Start at Login": this agent replaces it
    cat > "$plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>net.oxog.phonebox.agent</string>
  <key>ProgramArguments</key><array><string>$(xml_escape "$app/PhoneBoxAgent")</string></array>
  <key>EnvironmentVariables</key><dict>
    <key>PATH</key><string>/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin</string>
    <key>DOTNET_ROOT</key><string>$(xml_escape "$DOTNET_ROOT")</string>
  </dict>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><dict><key>SuccessfulExit</key><false/></dict>
</dict></plist>
EOF
    launchctl load "$plist"
  fi
else
  echo "==> Starting the agent"
  nohup "$app/PhoneBoxAgent" >/dev/null 2>&1 &
fi

if [ "$apk" = 1 ]; then
  adb="$(command -v adb || true)"
  [ -n "$adb" ] || { echo "adb not found (see the top of this script)" >&2; exit 1; }
  built="$root/android/app/build/outputs/apk/release/app-release.apk"
  sources="$root/android/app/src"
  apkfile=""
  for candidate in "$root"/dist/PhoneBox-*.apk "$built"; do
    if [ -f "$candidate" ] && { [ -z "$apkfile" ] || [ "$candidate" -nt "$apkfile" ]; }; then
      apkfile="$candidate"
    fi
  done
  if [ -z "$apkfile" ] || { [ -d "$sources" ] && [ -n "$(find "$sources" -type f -newer "$apkfile" -print -quit)" ]; }; then
    echo "==> Building the APK (needs the Android SDK)"
    (cd "$root/android" && chmod +x gradlew && ./gradlew assembleRelease --console=plain -q)
    apkfile="$built"
  fi
  echo "==> Installing $(basename "$apkfile") on the phone"
  # Bash 3.2 treats an empty array as unset under nounset (the macOS system shell).
  if [ -n "$serial" ]; then
    "$adb" -s "$serial" install -r "$apkfile"
    "$adb" -s "$serial" shell am start -n net.oxog.phonebox.deskpanel/.MainActivity >/dev/null
  else
    "$adb" install -r "$apkfile"
    "$adb" shell am start -n net.oxog.phonebox.deskpanel/.MainActivity >/dev/null
  fi
fi

# its port: the one saved in its settings (#682), 8765 unless changed under Settings › System › Local port
port=8765
if "$app/PhoneBoxAgent" --print-install-dir --write-port "$tmp/port" >/dev/null 2>&1 && [ -f "$tmp/port" ]; then
  saved="$(sed -n 's/^saved=\([0-9][0-9]*\)$/\1/p' "$tmp/port")"
  [ -z "$saved" ] || port="$saved"
fi
echo "PhoneBox is running. Settings: http://127.0.0.1:$port"
