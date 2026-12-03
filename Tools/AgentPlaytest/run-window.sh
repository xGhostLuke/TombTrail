#!/bin/bash
# usage: run-window.sh
# KS3 (plan "TombTrail Kartensystem", step 3): window around the player instead of the whole map (AgentPlaytest.Window.cs).
# Writes the 320x320 measurement map with make_measure_map.py into $TEMP/tombtrail-playtest/ks1maps (never into the repo) and runs
# AgentPlaytest.RunWindow through run-locked.sh. Log: $TEMP/tombtrail-playtest/ks3.log, result lines start with "[PLAYTEST] KS3".
S="$(cd "$(dirname "$0")" && pwd)"
LOGDIR="${AGENT_LOG_DIR:-$TEMP/tombtrail-playtest}"
MAPS="$LOGDIR/ks1maps"; mkdir -p "$MAPS"
python -I "$S/make_measure_map.py" 320 320 "$MAPS/ks_320x320.txt" || { echo "Kartengenerator fehlgeschlagen"; exit 5; }
export AGENT_KS_MAPDIR="$(cygpath -m "$MAPS")"
bash "$S/run-locked.sh" AgentPlaytest.RunWindow "${1:-ks3}" noquit
rc=$?
grep -a "\[PLAYTEST\] \(KS3\|FAIL\|RESULT\|WATCHDOG\)" "$LOGDIR/${1:-ks3}.log"
exit $rc
