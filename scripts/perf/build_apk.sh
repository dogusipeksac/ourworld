#!/bin/bash
# build_apk.sh <etiket> [BuildPerfApkBatchmode|BuildPerfDevApkBatchmode]: GridroamApk kopyasinda olcum APK'si derler.
set -u; L=$1; M=${2:-BuildPerfApkBatchmode}; O=$(cd "$(dirname "$0")/../.." && pwd)/Logs/Perf/apk; mkdir -p "$O"
cd ~/GridroamApk || exit 1; rm -f Builds/Android/OurWorld_Perf*.apk
/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath "$HOME/GridroamApk" -buildTarget Android -executeMethod OurWorld.Editor.PerfBuildTools.$M -logFile "$O/$L.log"
echo "apk rc=$?"; grep -hE 'error CS|\[PerfBuildTools\]' "$O/$L.log" | sort -u | head -12 | cut -c1-260
A=$(ls Builds/Android/OurWorld_Perf*.apk 2>/dev/null | head -1); [ -n "$A" ] && cp -c "$A" "$O/$L.apk" && ls -la "$O/$L.apk"
