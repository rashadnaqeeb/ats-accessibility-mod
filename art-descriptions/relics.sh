#!/bin/bash
# Photograph every glade object in out/game/todo.txt, idle and active, 12 at a time. Needs the rig with shot.cs and studio.cs loaded.
export PATH=$HOME/ats-rig/bin:$PATH
cd "$(dirname "$0")"; : > out/game/errors.txt; i=0
flush() {
  [ $i = 0 ] && return
  ev 'TimeRuntimeTools.SetSeason("Clearance"); T.GS.TimeScaleService.Change(1f,true,true); 1' >/dev/null
  sleep 3; ev 'Studio.ShootAll("")' | head -1
  ev 'Studio.Active(true)' | head -1; sleep 3; ev 'Studio.ShootAll(" - active")' >/dev/null
  ev 'Studio.Clear(); 1' >/dev/null; i=0
}
while IFS= read -r n || [ -n "$n" ]; do
  [ -z "$n" ] && continue
  r=$(ev "Studio.Put(\"$n\",$i)" | head -1); case $r in "=> "*) i=$((i+1));; *) echo "$n: $r" >> out/game/errors.txt;; esac
  [ $i = 12 ] && flush
done < out/game/todo.txt
flush
