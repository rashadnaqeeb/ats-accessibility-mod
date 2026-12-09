#!/bin/sh
# Put the current build into the owner's own copy of the game, on the owner's word only.
#   tools/play/deploy.sh            game running: swap the module and strings in, no restart
#   tools/play/deploy.sh --full     game stopped: everything, with the dev server on
#   tools/play/deploy.sh --release  game stopped: the release build, dev server off
# Never mutes and never caps the frame rate: the owner is playing. A change under src/Host needs --full.
set -e
here=$(cd "$(dirname "$0")" && pwd)
. "$here/../rig/common.sh"
repo=$(cd "$here/../.." && pwd)
game="$STEAM_ROOT/steamapps/common/Against the Storm"
dest="$game/BepInEx/plugins/ATSAccessibility"
[ -d "$dest" ] || die "the mod is not installed in $game"

running() { pgrep -fl "[A]gainst the Storm.exe" | grep -vq ats-rig; }
mode=${1:-reload}
config=Debug
case $mode in
  reload) ;;
  --full) ;;
  --release) config=Release ;;
  *) die "unknown option $mode" ;;
esac

if [ "$mode" = reload ]; then
  curl -s -m 3 "$DEV_URL/health" | grep '^plugin folder: ' | tr '\\' '/' | grep -q '/steamapps/common/Against the Storm/' \
    || die "the owner's game does not answer on $DEV_URL (not running, or not a --full deploy)"
elif running; then die "the game is running: ask the owner to quit it"; fi

(cd "$repo" && dotnet build -c $config -v q -nologo) || die "the build failed"
stage="$repo/build/$config"

mkdir -p "$dest/module"
rm -f "$dest/module/ATSAccessibility.Module.pdb"
cp -f "$stage/module/ATSAccessibility.Module.dll" "$dest/module/"
if [ -f "$stage/module/ATSAccessibility.Module.pdb" ]; then cp -f "$stage/module/ATSAccessibility.Module.pdb" "$dest/module/"; fi
rsync -a --delete --exclude '*.map' "$repo/assets/" "$dest/assets/"

if [ "$mode" = reload ]; then
  out=$(curl -s -m 60 -X POST --data '' "$DEV_URL/reload")
  # Only the assets changed: the game refuses the same module twice, and the assets are read only
  # when a module loads. Build a module with a new name so the reload goes through.
  if echo "$out" | grep -q unchanged; then
    (cd "$repo" && dotnet build module/ATSAccessibility.Module.csproj -c $config --no-incremental -v q -nologo) || die "the build failed"
    cp -f "$stage/module/ATSAccessibility.Module.dll" "$dest/module/"
    if [ -f "$stage/module/ATSAccessibility.Module.pdb" ]; then cp -f "$stage/module/ATSAccessibility.Module.pdb" "$dest/module/"; fi
    out=$(curl -s -m 60 -X POST --data '' "$DEV_URL/reload")
  fi
  echo "$out"
  exit
fi

cp -f "$stage/ATSAccessibility.dll" "$repo/prism/native/win-x64/prism.dll" "$repo/vendor/loadstar.dll" "$dest/"
rm -f "$dest/dev-server" "$dest/dev-mute" "$dest/dev-fps" "$dest/Mono.CSharp.dll"
if [ $config = Debug ]; then
  cp -f "$repo/vendor/Mono.CSharp.dll" "$dest/"
  : > "$dest/dev-server"
fi
echo "deployed $config to $dest"
