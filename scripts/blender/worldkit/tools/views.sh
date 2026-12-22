#!/bin/bash
# views.sh <tag> <viewsA> [viewsB]  - two clones side by side, B synced from A
S=/private/tmp/claude-501/s/202538450945/scratchpad; A=~/GridroamArtTest; B=~/GridroamArtTest2; T=$1
run(){ perl -e 'alarm 420; exec @ARGV' /Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath "$1" -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode artaudit -botSeconds 300 -artTag $T -artInventory ${INV:-0} -artFarm ${FARM:-0} -artPrims ${PRIMS:-0} -artRay "${RAY:-}" -artNear "${NEAR:-}" -artHour ${HOUR:-14} -artFind "${FIND:-}" -artOnly "$2" -logFile "$1/Logs/art_$T.log" >/dev/null 2>&1; echo "exit $?"; grep -E 'error CS|\[WorldKit\]|Shader error|Exception' "$1/Logs/art_$T.log" | sort | uniq -c | head -12; }
if [ -n "$3" ]; then rsync -a --delete $A/Assets/ $B/Assets/; run $B "$3" & fi
run $A "$2"; wait
[ -n "$3" ] && { mkdir -p $A/Logs/ArtAudit/$T; tail -n +2 $B/Logs/ArtAudit/$T/views.csv >> $A/Logs/ArtAudit/$T/views.csv; cp $B/Logs/ArtAudit/$T/*.jpg $A/Logs/ArtAudit/$T/; }
exit 0
