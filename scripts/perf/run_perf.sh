#!/bin/bash
# Kullanim: run_perf.sh <OW_Perf_*> <etiket> <apk> <tekrar> <sure_sn> <unity argumanlari...>
# Yalniz OW_Perf_* emulatorlerini acar; sonucu Logs/Perf/<etiket>/ altina ceker, sonunda emulatoru kapatir.
set -u
AVD=$1; L=$2; APK=$3; N=$4; T=$5; shift 5; ARGS="$*"
case $AVD in OW_Perf_*) ;; *) echo "yalniz OW_Perf_*"; exit 2;; esac
S=$HOME/Library/Android/sdk; PORT=5580; D=emulator-$PORT; P=com.dogusipeksac.ourworld
adb(){ "$S/platform-tools/adb" -s $D "$@"; }
cd "$(dirname "$0")/../.." || exit 1; O=Logs/Perf/$L; mkdir -p "$O"
"$S/emulator/emulator" -avd "$AVD" -port $PORT -no-snapshot -no-boot-anim -no-audio -no-window -gpu host > "$O/emulator.log" 2>&1 &
EPID=$!; trap 'adb emu kill >/dev/null 2>&1; sleep 5; kill $EPID 2>/dev/null' EXIT
for i in $(seq 90); do [ "$(adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = 1 ] && break; sleep 2; done
[ "$(adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = 1 ] || { echo "emulator acilmadi"; tail -5 "$O/emulator.log"; exit 1; }
adb shell cmd connectivity airplane-mode enable; adb shell svc wifi disable; adb shell svc data disable
adb install -r -g "$APK" 2>&1 | tail -1
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell settings put system screen_off_timeout 1800000; adb shell input keyevent 82; sleep 60
ACT=$(adb shell cmd package resolve-activity --brief $P | tail -1 | tr -d '\r')
for r in $(seq "$N"); do
  adb shell am force-stop $P; adb logcat -c; adb shell "am start -n $ACT -e unity '$ARGS'" >/dev/null
  t=0; until adb logcat -d -s Unity 2>/dev/null | grep -q '\[PERF\] DONE'; do
    sleep 5; t=$((t+5)); [ $t -ge "$T" ] && { echo "kosu $r: SURE DOLDU"; break; }
    [ $t -gt 30 ] && [ -z "$(adb shell pidof $P)" ] && { echo "kosu $r: UYGULAMA KAPANDI"; break; }
  done
  adb logcat -d > "$O/logcat_$r.txt"; adb shell dumpsys meminfo $P > "$O/meminfo_$r.txt" 2>&1
  adb exec-out screencap -p > "$O/ekran_$r.png"
  F=$(grep -o '\[PERF\] DONE [^ ]*' "$O/logcat_$r.txt" | tail -1 | awk '{print $3}' | tr -d '\r')
  [ -n "$F" ] && adb pull "/sdcard/Android/data/$P/files/$(basename "$F")" "$O/run_$r.json" 2>&1 | tail -1
  case "$ARGS" in *texstream*) for f in $(adb shell ls /sdcard/Android/data/$P/files/ | tr -d '\r' | grep '^tex_'); do adb pull "/sdcard/Android/data/$P/files/$f" "$O/$f" >/dev/null 2>&1; done;; esac
  case "$ARGS" in *check*) adb pull "/sdcard/Android/data/$P/files/phone_room.png" "$O/phone_room_$r.png" >/dev/null 2>&1; grep -o '\[PHONE\].*' "$O/logcat_$r.txt";; esac
done
adb shell am force-stop $P
