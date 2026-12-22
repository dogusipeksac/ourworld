#!/bin/bash
# bot1.sh <A|B> <mode> <seconds>
[ $1 = A ] && C=~/GridroamArtTest || C=~/GridroamArtTest2
perl -e "alarm $(($3+260)); exec @ARGV" /Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath $C -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode $2 -botSeconds $3 -logFile $C/Logs/bot_$2.log >/dev/null 2>&1; echo "$1 $2 exit $?"
