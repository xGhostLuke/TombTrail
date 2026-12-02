#!/bin/bash
# usage: run-measure.sh [size ...]      (default sizes: 80x50 160x160 320x320)
# KS1 (plan "TombTrail Kartensystem", step 1): measures how the map size scales. Writes the measurement maps with
# make_measure_map.py into $TEMP/tombtrail-playtest/ks1maps (never into the repo), then runs one Unity batch run per size
# (one after the other, never two editors at once) through run-locked.sh. Logs: $TEMP/tombtrail-playtest/ks1_<size>.log,
# result lines start with "[PLAYTEST] KS1".
S="$(cd "$(dirname "$0")" && pwd)"
LOGDIR="${AGENT_LOG_DIR:-$TEMP/tombtrail-playtest}"
MAPS="$LOGDIR/ks1maps"; mkdir -p "$MAPS"
SIZES=("$@"); [ ${#SIZES[@]} -eq 0 ] && SIZES=(80x50 160x160 320x320)
export AGENT_KS_MAPDIR="$(cygpath -m "$MAPS")"
rc=0
for size in "${SIZES[@]}"; do
    w="${size%x*}"; h="${size#*x}"
    python -I "$S/make_measure_map.py" "$w" "$h" "$MAPS/ks_$size.txt" || { echo "Kartengenerator fehlgeschlagen: $size"; exit 5; }
    export AGENT_KS_SIZE="$size"
    bash "$S/run-locked.sh" AgentPlaytest.RunMeasure "ks1_$size" noquit || rc=$?
    echo "--- $size (Exit $rc)"
    grep -a "\[PLAYTEST\] \(KS1\|RESULT\|WATCHDOG\|FAIL\)" "$LOGDIR/ks1_$size.log"
done
exit $rc
