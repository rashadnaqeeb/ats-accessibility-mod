#!/bin/sh
# Start the rig's game outside Steam's launcher, through NotProton's own run script, with
# Steam attached (the game waits for Steam to initialise). Returns once the dev server answers.
#   tools/rig/launch.sh <rig path> [--no-wait]
# The game is windowed, muted (deploy.sh writes the mute marker) and never needs focus.
# No Sommelier helper is started, so nothing can reach the Mac's screen reader.
set -e
here=$(cd "$(dirname "$0")" && pwd)
. "$here/common.sh"

rig=$(rig_path "${1:-}")
wait_for_server=1
[ "${2:-}" = "--no-wait" ] && wait_for_server=0

if rig_running "$rig"; then die "the rig game is already running (tools/rig/stop.sh stops it)"; fi
pgrep -q steam_osx || die "Steam is not running: the game needs it to start"
[ -f "$(rig_plugin_dir "$rig")/dev-mute" ] || die "the mod is not deployed with the mute marker: run deploy.sh first"

run="${NOTPROTON_RUN:-$(ls -d "$STEAM_ROOT"/compatibilitytools.d/notproton-*/run 2>/dev/null | sort -V | tail -1)}"
[ -x "$run" ] || die "NotProton's run script not found (set NOTPROTON_RUN)"

mkdir -p "$rig/logs"
front_app() { lsappinfo info "$(lsappinfo front)" 2>/dev/null | head -1 | cut -d'"' -f2; }
front_before=$(front_app)

# A clean environment: nothing from the calling shell reaches the game.
# SOMMELIER_PORT points the speech forwarder at a port no Sommelier helper listens on, so even if
# the owner is playing another game through Sommelier, the rig cannot reach its helper. This is
# the second barrier; the mute marker is the first.
(
  cd "$rig/game"
  nohup env -i HOME="$HOME" USER="${USER:-$(id -un)}" LOGNAME="${LOGNAME:-$(id -un)}" \
    PATH="/usr/bin:/bin:/usr/sbin:/sbin" TMPDIR="${TMPDIR:-/tmp}" LANG="${LANG:-en_US.UTF-8}" \
    STEAM_COMPAT_DATA_PATH="$rig/compatdata/$APP_ID" \
    STEAM_COMPAT_INSTALL_PATH="$rig/game" \
    STEAM_COMPAT_APP_ID=$APP_ID \
    STEAM_COMPAT_CLIENT_INSTALL_PATH="$STEAM_ROOT/Steam.AppBundle/Steam/Contents/MacOS" \
    SteamAppId=$APP_ID SteamGameId=$APP_ID \
    WINEDLLOVERRIDES="winhttp=n,b" \
    SOMMELIER_PORT=47899 \
    ATS_DEV=1 ATS_DEV_PORT="$DEV_PORT" \
    "$run" waitforexitandrun "$rig/game/Against the Storm.exe" \
    > "$rig/logs/launch.log" 2>&1 &
)

echo "launched; front app before: ${front_before:-unknown}"
[ "$wait_for_server" = 1 ] || exit 0

i=0
while [ $i -lt 180 ]; do
  if dev_up "$rig"; then
    front_after=$(front_app)
    echo "dev server up after ${i}s; front app now: ${front_after:-unknown}"
    if [ "$front_after" != "$front_before" ]; then echo "warning: the front app changed during launch (the game may have taken focus)"; fi
    exit 0
  fi
  sleep 1
  i=$((i + 1))
done
die "the dev server did not answer within 180s (see $rig/logs/launch.log and game/BepInEx/LogOutput.log)"
