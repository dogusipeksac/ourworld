#!/bin/bash
# Usage: run_bot.sh <copy> <label> <seconds> <mode|editmode> [bot args...]   Report and log go to Logs/Omni/runs/<label>/
set -uo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"; COPY=$1; LABEL=$2; SECS=$3; MODE=$4; shift 4
U=/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity
P="$HOME/$COPY"; OUT="$ROOT/Logs/Omni/runs/$LABEL"; mkdir -p "$OUT"; touch "$OUT/.start"
grep -q "^  companyName: $COPY\$" "$P/ProjectSettings/ProjectSettings.asset" || { echo "wrong companyName in $P" >&2; exit 2; }
if [ "$MODE" = editmode ]; then set -- -runTests -testPlatform EditMode -testResults "$OUT/tests.xml" "$@"
else set -- -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode "$MODE" -botSeconds "$SECS" "$@"; fi
perl -e 'alarm shift; exec @ARGV' $((SECS+900)) "$U" -batchmode -projectPath "$P" "$@" -logFile "$OUT/unity.log" < /dev/null; RC=$?
find "$P/Logs" -maxdepth 1 -type f -newer "$OUT/.start" -not -name '*.log' -exec cp {} "$OUT/" \;
[ -d "$P/Logs/Omni" ] && rsync -a "$P/Logs/Omni/" "$OUT/omni/"
echo "$LABEL rc=$RC compile_errors=$(grep -c 'error CS' "$OUT/unity.log")"
