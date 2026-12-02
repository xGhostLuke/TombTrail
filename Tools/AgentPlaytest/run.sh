#!/bin/bash
# usage: run.sh <Class.Method> <logname> [noquit]
# Copies the temp tools into the project, runs Unity in batchmode, removes them again.
S="$(cd "$(dirname "$0")" && pwd)"
P="$(cd "$S/../.." && pwd)"   # repo root: two levels above Tools/AgentPlaytest/
WIN_P="$(cygpath -w "$P")"
LOGDIR="${AGENT_LOG_DIR:-$TEMP/tombtrail-playtest}"; mkdir -p "$LOGDIR"; WIN_S="$(cygpath -m "$LOGDIR")"
cd "$P" || exit 9
lockcheck() { powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$S/lockcheck.ps1")"; return $?; }
lockcheck || { echo "LOCKED: Unity ist offen, nichts geaendert"; exit 3; }
mkdir -p Assets/__AgentTemp
cp "$S"/tools/*.cs Assets/__AgentTemp/
QUIT="-quit"; [ "$3" = "noquit" ] && QUIT=""
export MSYS_NO_PATHCONV=1
export AGENT_PLAYTEST=""; [ "$3" = "noquit" ] && export AGENT_PLAYTEST="1"
timeout 480 "/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Unity.exe" -batchmode $QUIT -projectPath "$WIN_P" -logFile "$WIN_S/$2.log" -executeMethod "$1"
EC=$?
unset MSYS_NO_PATHCONV
rm -rf Assets/__AgentTemp Assets/__AgentTemp.meta
sleep 1; lockcheck >/dev/null
echo "Unity exit: $EC"
grep -n "error CS\|Scripts have compiler errors\|executeMethod method .* threw\|Exception:" "$LOGDIR/$2.log" | head -20
exit $EC
