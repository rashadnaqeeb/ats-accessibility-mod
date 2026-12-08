#!/bin/bash
# Photograph every building working or lived in, 12 at a time. The rig must be running with shot.cs and states.cs loaded.
export PATH=$HOME/ats-rig/bin:$PATH
cd "$(dirname "$0")"; : > out/game/states.txt; : > out/game/errors.txt
i=0
flush() {
  [ $i = 0 ] && return
  ev 'TimeRuntimeTools.SetSeason("Clearance"); T.GS.TimeScaleService.Change(1f,true,true); 1' >/dev/null
  ev 'States.DiffAll()' | grep '#' | sed 's/^=> //' >> out/game/states.txt
  sleep 3; ev 'States.ShootAll(" - active")' | head -1; ev 'States.Clear(); 1' >/dev/null; i=0
}
while IFS= read -r n || [ -n "$n" ]; do
  r=$(ev "States.Put(\"$n\",$i)" | head -1); case $r in "=> "*) i=$((i+1));; *) echo "$n: $r" >> out/game/errors.txt;; esac
  [ $i = 12 ] && flush
done < out/game/names.txt
flush
