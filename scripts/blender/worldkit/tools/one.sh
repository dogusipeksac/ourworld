#!/bin/bash
# one.sh <A|B> <tag> <views>  - game views in one clone (no sync)
[ $1 = A ] && C=~/GridroamArtTest || C=~/GridroamArtTest2
perl -e 'alarm 420; exec @ARGV' /Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath $C -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode artaudit -botSeconds 300 -artTag $2 -artInventory ${INV:-0} -artFarm ${FARM:-0} -artRay "${RAY:-}" -artNear "${NEAR:-}" -artHour ${HOUR:-14} -artFind "${FIND:-}" -artOnly "$3" -logFile $C/Logs/art_$2.log >/dev/null 2>&1; echo "$1 exit $?"; grep -E 'error CS|\[WorldKit\]|Shader error|Exception' $C/Logs/art_$2.log | sort | uniq -c | head
[ $1 = B ] && { mkdir -p ~/GridroamArtTest/Logs/ArtAudit/$2; cp $C/Logs/ArtAudit/$2/* ~/GridroamArtTest/Logs/ArtAudit/$2/; }
