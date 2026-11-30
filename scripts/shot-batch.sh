#!/bin/bash
# Run a list of --shot commands, several at a time.
# Usage (repo root):  bash scripts/shot-batch.sh [-j N] <list file> <client exe> <out dir>
#   list file  one shot per line: "<name> <--shot arguments>" (no quotes; lines that start with # and empty lines are skipped). scripts/shot-suite.txt is the full suite.
#   client exe the exe to run, e.g. MushTown.Client/bin/Debug/net8.0-windows/MushTown.Client.exe (an old build for an old-against-new compare)
#   out dir    gets <name>.png, <name>.log (the output of the exe) and times.txt ("<name> <milliseconds> <exit code>", sorted by name).
#              A png of an earlier run of the same name is deleted first, so a shot that crashes cannot leave an old png behind.
#   -j N       how many exes run at the same time. Default: a quarter of the CPU threads, at most 8. The pngs do not depend on it.
# FILTER=<regex> runs only the names that match.
# SDL_DIRECTINPUT_ENABLED=0 is set for the exes (the shot does not use game controllers; SDL then skips looking for them, about 0.4 s per shot). It does not change the png.
#   To run without it: SDL_DIRECTINPUT_ENABLED=1 bash scripts/shot-batch.sh ...
# Run the old exe and the new exe into two out dirs, then: python scripts/shot-compare.py <old dir> <new dir>
# The png has the size of the screen it is made on: compare only runs made on the same display setting.
set -u
J=$(( $(nproc) / 4 )); [ $J -gt 8 ] && J=8; [ $J -lt 1 ] && J=1
if [ "${1:-}" = "-j" ]; then J=$2; shift 2; fi
[ $# -eq 3 ] || { echo "usage: bash scripts/shot-batch.sh [-j N] <list file> <client exe> <out dir>"; exit 2; }
LIST=$1; EXE=$(realpath "$2"); OUT=$3
mkdir -p "$OUT"; OUT=$(realpath "$OUT")
rm -f "$OUT"/*.time
export EXE OUT
export SDL_DIRECTINPUT_ENABLED=${SDL_DIRECTINPUT_ENABLED:-0}
run_one() { # one list line: name and arguments
  local name=${1%% *} args=${1#* }
  [ "$args" = "$1" ] && args=
  local t0=$(date +%s%N)
  rm -f "$OUT/$name.png"
  "$EXE" --shot "$OUT/$name.png" $args > "$OUT/$name.log" 2>&1
  local code=$?
  echo "$name $(( ($(date +%s%N) - t0) / 1000000 )) $code" > "$OUT/$name.time"
}
export -f run_one
T0=$(date +%s%N)
grep -v -E '^\s*(#|$)' "$LIST" | tr -d '\r' | awk -v f="${FILTER:-.}" '$1 ~ f' | xargs -d '\n' -P "$J" -n 1 bash -c 'run_one "$0"'
WALL=$(( ($(date +%s%N) - T0) / 1000000 ))
cat "$OUT"/*.time | sort > "$OUT/times.txt"
rm -f "$OUT"/*.time
awk -v wall=$WALL -v j=$J '{s+=$2; n++; if ($3 != 0) bad++} END {printf "%d shots, %d with a non-zero exit code, %d at a time, wall %.1f s, one shot %.2f s on average (sum %.1f s)\n", n, bad, j, wall/1000, s/n/1000, s/1000}' "$OUT/times.txt" | tee "$OUT/summary.txt"
