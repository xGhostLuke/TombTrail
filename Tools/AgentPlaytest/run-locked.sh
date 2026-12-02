#!/bin/bash
# usage: run-locked.sh <Class.Method> <logname> [noquit]
# Same as run.sh, but waits for a shared lock first, so parallel agents never start Unity
# on the same project at once (run.sh also shares Assets/__AgentTemp). Lock = a directory,
# mkdir is atomic. Waits up to 30 minutes; a lock older than 20 minutes counts as stale.
S="$(cd "$(dirname "$0")" && pwd)"
LOCK="${TEMP:-/tmp}/tombtrail-unity.lock"
waited=0
until mkdir "$LOCK" 2>/dev/null; do
    if [ -n "$(find "$LOCK" -maxdepth 0 -mmin +20 2>/dev/null)" ]; then
        echo "STALE LOCK: $LOCK ist aelter als 20 min ($(cat "$LOCK/owner" 2>/dev/null)). Nicht entfernt, Orchestrator fragen."
        exit 4
    fi
    if [ "$waited" -ge 1800 ]; then
        echo "LOCK TIMEOUT: 30 min gewartet auf $(cat "$LOCK/owner" 2>/dev/null)"
        exit 4
    fi
    sleep 15; waited=$((waited + 15))
done
echo "$2 $(date +%H:%M:%S)" > "$LOCK/owner"
trap 'rm -rf "$LOCK"' EXIT
[ "$waited" -gt 0 ] && echo "Lock nach ${waited}s erhalten"
bash "$S/run.sh" "$@"
