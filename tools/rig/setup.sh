#!/bin/sh
# Build the test rig: a private copy of the game and of its Wine prefix, with the old mod
# removed, the prefix's audio switched off, the owner's saves backed up once, and the game
# decompiled. Each step is skipped when already done, so it is safe to run again.
#   tools/rig/setup.sh [rig path]        (default ~/ats-rig)
# The copies are APFS clones, so they take seconds and almost no disk space.
set -e
here=$(cd "$(dirname "$0")" && pwd)
. "$here/common.sh"

rig="${1:-$HOME/ats-rig}"
mkdir -p "$rig"
rig=$(cd "$rig" && pwd -P)
steam=$(cd "$STEAM_ROOT" && pwd -P)
case "$rig/" in "$steam"/*|*/steamapps/*|*/Steam/*) die "refusing a path under Steam's folder: $rig" ;; esac
steamapps="$STEAM_ROOT/steamapps"
mkdir -p "$rig/compatdata"

real_saves="$steamapps/compatdata/$APP_ID/pfx/drive_c/users/steamuser/AppData/LocalLow/Eremite Games/Against the Storm"
if [ ! -e "$rig/owner-saves-backup" ]; then
  cp -cR "$real_saves" "$rig/owner-saves-backup"
  chmod -R a-w "$rig/owner-saves-backup"
  echo "backed up the owner's saves (read only)"
fi

if [ ! -e "$rig/game" ]; then
  cp -cR "$steamapps/common/Against the Storm" "$rig/game"
  rm -rf "$rig/game/BepInEx/plugins/ATSAccessibility"
  echo "cloned the game, removed the old mod"
fi

if [ ! -e "$rig/compatdata/$APP_ID" ]; then
  cp -cR "$steamapps/compatdata/$APP_ID" "$rig/compatdata/$APP_ID"
  echo "cloned the Wine prefix"
fi

# No audio driver in the rig prefix: the game gets no sound device at all, so nothing it or
# any library in it does can make a sound. (An empty driver list is Wine's documented way.)
user_reg="$rig/compatdata/$APP_ID/pfx/user.reg"
if ! grep -q '^\[Software\\\\Wine\\\\Drivers\]' "$user_reg"; then
  printf '\n[Software\\\\Wine\\\\Drivers] %s\n#time=1dc0000000000000\n"Audio"=""\n' "$(date +%s)" >> "$user_reg"
  echo "switched the prefix's audio driver off"
fi

if [ ! -d "$rig/game-source/Eremite" ]; then
  if [ ! -x "$rig/tools/ilspy/ilspycmd" ]; then
    mkdir -p "$rig/tools"
    dotnet tool install ilspycmd --tool-path "$rig/tools/ilspy"
  fi
  managed="$rig/game/Against the Storm_Data/Managed"
  mkdir -p "$rig/game-source"
  "$rig/tools/ilspy/ilspycmd" -p -o "$rig/game-source" -r "$managed" "$managed/Assembly-CSharp.dll"
  echo "decompiled Assembly-CSharp to $rig/game-source"
fi

echo "rig ready at $rig"
