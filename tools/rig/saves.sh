#!/bin/sh
# Keep and restore snapshots of the rig's save folder. The game reads its saves at start, so
# restore only while the game is stopped.
#   tools/rig/saves.sh <rig path> list
#   tools/rig/saves.sh <rig path> snapshot <name>     copy the current saves to <rig>/saves/<name>
#   tools/rig/saves.sh <rig path> restore <name>      replace the current saves with that snapshot
#   tools/rig/saves.sh <rig path> restore owner       ... with the owner's saves as first copied
# The owner's backup (<rig>/owner-saves-backup) is only ever read.
set -e
here=$(cd "$(dirname "$0")" && pwd)
. "$here/common.sh"

rig=$(rig_path "${1:-}")
verb="${2:-list}"
name="${3:-}"
live=$(rig_saves_dir "$rig")
store="$rig/saves"
mkdir -p "$store"

case $name in */*|.*) die "bad snapshot name" ;; esac

case $verb in
  list)
    echo "owner (read only)"
    ls "$store"
    ;;
  snapshot)
    [ -n "$name" ] && [ "$name" != owner ] || die "give a snapshot name (not 'owner')"
    rm -rf "${store:?}/$name"
    cp -cR "$live" "$store/$name"
    rm -f "$store/$name"/Player*.log
    echo "saved snapshot $name"
    ;;
  restore)
    [ -n "$name" ] || die "give a snapshot name"
    if rig_running "$rig"; then die "stop the rig game before restoring saves"; fi
    if [ "$name" = owner ]; then src="$rig/owner-saves-backup"; else src="$store/$name"; fi
    [ -d "$src" ] || die "no snapshot $name"
    rm -rf "$live"
    cp -cR "$src" "$live"
    chmod -R u+w "$live"
    echo "restored $name"
    ;;
  *) die "unknown verb $verb" ;;
esac
