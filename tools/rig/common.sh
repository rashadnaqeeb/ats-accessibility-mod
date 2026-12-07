# Shared by the rig scripts. Source it; do not run it.
# The rig is a private copy of the game and its Wine prefix (default ~/ats-rig), so nothing here
# may ever point into Steam's own folders.

APP_ID=1336490
STEAM_ROOT="$HOME/Library/Application Support/Steam"
DEV_PORT="${ATS_DEV_PORT:-8773}"
DEV_URL="http://127.0.0.1:$DEV_PORT"

die() { echo "error: $*" >&2; exit 1; }

# rig_path <arg>: print the absolute rig path, refusing anything under Steam's folder.
rig_path() {
  [ -n "${1:-}" ] || die "give the rig path, for example: $0 ~/ats-rig"
  [ -d "$1" ] || die "no such folder: $1"
  rig=$(cd "$1" && pwd -P)
  steam=$(cd "$STEAM_ROOT" 2>/dev/null && pwd -P || echo "$STEAM_ROOT")
  case "$rig/" in
    "$steam"/*|*/steamapps/*|*/Steam/*) die "refusing a path under Steam's folder: $rig" ;;
  esac
  [ -f "$rig/game/Against the Storm.exe" ] || die "$rig/game is not a copy of the game (run setup.sh first)"
  printf '%s\n' "$rig"
}

rig_plugin_dir() { printf '%s\n' "$1/game/BepInEx/plugins/ATSAccessibility"; }
rig_prefix() { printf '%s\n' "$1/compatdata/$APP_ID/pfx"; }
rig_saves_dir() { printf '%s\n' "$1/compatdata/$APP_ID/pfx/drive_c/users/steamuser/AppData/LocalLow/Eremite Games/Against the Storm"; }

# The rig's game processes, if any: the launcher, Wine's steam.exe shim and the game itself.
# Wine shows the path with Z: and backslashes, the launcher shows the Mac path, so match the
# rig's full path with either separator. The owner's real game never matches.
rig_pids() {
  pattern=$(printf '%s' "$1/game/Against the Storm.exe" | sed -e 's/[.[\*^$()+?{|]/\\&/g' -e 's#/#[/\\\\]#g')
  pgrep -f "$pattern" 2>/dev/null || true
}

rig_running() { [ -n "$(rig_pids "$1")" ]; }

# dev_up <rig>: the dev server answers AND it is this rig's game. Another copy of the game with a
# debug build would answer on the same port; nothing here may ever talk to it.
dev_up() {
  curl -s -m 2 "$DEV_URL/health" 2>/dev/null | grep '^plugin folder: ' | tr '\\' '/' | grep -qF "$1/game/"
}
