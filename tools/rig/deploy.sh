#!/bin/sh
# Copy the built mod into the rig. A build never does this itself.
#   tools/rig/deploy.sh <rig path> [--module-only]
# Build first: dotnet build. Then, with the game running, a module-only deploy followed by
#   curl -X POST --data '' http://127.0.0.1:8773/reload
# swaps the new module in without a restart. A full deploy needs the game stopped (the host
# dll is locked while it runs).
# Every deploy writes the markers that switch the dev server on, mute speech and game audio
# from the first frame, and cap the frame rate at 30. The rig never speaks aloud.
set -e
here=$(cd "$(dirname "$0")" && pwd)
. "$here/common.sh"
repo=$(cd "$here/../.." && pwd)

rig=$(rig_path "${1:-}")
shift
config=Debug
module_only=0
for arg in "$@"; do
  case $arg in
    --module-only) module_only=1 ;;
    *) die "unknown option $arg" ;;
  esac
done

stage="$repo/build/$config"
[ -f "$stage/ATSAccessibility.dll" ] && [ -f "$stage/module/ATSAccessibility.Module.dll" ] \
  || die "nothing staged in $stage: run dotnet build first"

dest=$(rig_plugin_dir "$rig")
mkdir -p "$dest/module"

# The module is loaded from bytes and never locked: always safe to overwrite.
cp -f "$stage/module/ATSAccessibility.Module.dll" "$dest/module/"
if [ -f "$stage/module/ATSAccessibility.Module.pdb" ]; then cp -f "$stage/module/ATSAccessibility.Module.pdb" "$dest/module/"; fi

# Assets: string tables and the like. The .map files beside the tables are for the string
# tools only and are not shipped.
if [ -d "$repo/assets" ]; then
  rsync -a --delete --exclude '*.map' "$repo/assets/" "$dest/assets/"
fi

if [ "$module_only" = 0 ]; then
  if rig_running "$rig"; then die "the rig game is running: stop it first, or use --module-only"; fi
  cp -f "$stage/ATSAccessibility.dll" "$dest/"
  cp -f "$repo/prism/native/win-x64/prism.dll" "$dest/"
  cp -f "$repo/vendor/loadstar.dll" "$dest/"
  if [ "$config" = Debug ]; then cp -f "$repo/vendor/Mono.CSharp.dll" "$dest/"; fi
  # Sommelier's forwarder sits beside prism.dll, as `sommelier patch` would put it. It only
  # speaks when a Sommelier helper is running, which the rig's launch script never starts.
  bridge="$HOME/Library/Application Support/Sommelier/win/x64/prism_orca_bridge.dll"
  if [ -f "$bridge" ]; then cp -f "$bridge" "$dest/"; fi
fi

# Only debug builds go to the rig: a release build has no mute and no dev server.
if [ "$config" = Debug ]; then
  : > "$dest/dev-server"
  : > "$dest/dev-mute"
  echo 30 > "$dest/dev-fps"   # the rig runs in the background: keep it off the owner's GPU
fi

echo "deployed $config to $dest$( [ "$module_only" = 1 ] && echo ' (module and assets only)')"
