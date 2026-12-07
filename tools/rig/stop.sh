#!/bin/sh
# Stop the rig's game. Asks it to quit through the dev server, then kills what is left,
# including the rig prefix's wineserver. Safe to run when nothing is running.
#   tools/rig/stop.sh <rig path>
here=$(cd "$(dirname "$0")" && pwd)
. "$here/common.sh"

rig=$(rig_path "${1:-}") || exit 1

if dev_up "$rig"; then
  curl -s -m 5 -X POST --data '' "$DEV_URL/quit" > /dev/null
  i=0
  while rig_running "$rig" && [ $i -lt 20 ]; do sleep 1; i=$((i + 1)); done
fi

if rig_running "$rig"; then
  echo "still running; killing"
  # shellcheck disable=SC2046
  kill -9 $(rig_pids "$rig") 2>/dev/null
  sleep 1
fi

# The prefix's own wineserver and helper processes. NotProton's run script does this itself
# after a clean exit; this covers a hang or a killed launcher.
runner=$(sed -n 's/^runner: .* at \(.*\)$/\1/p' "$rig/compatdata/$APP_ID/notproton-run.log" 2>/dev/null | tail -1)
for ws in "$runner/bin/wineserver" "$runner/bin/wineserver-arm64"; do
  if [ -x "$ws" ]; then WINEPREFIX="$(rig_prefix "$rig")" "$ws" -k 2>/dev/null; fi
done

if rig_running "$rig"; then echo "could not stop the rig game" >&2; exit 1; fi
echo "stopped"
