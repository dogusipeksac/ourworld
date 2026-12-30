#!/bin/bash
# Copies the project into a test copy with its own save folder. Usage: sync_copy.sh [GridroamBotTest|GridroamPerfTest]
set -euo pipefail
NAME="${1:-GridroamBotTest}"
case "$NAME" in GridroamBotTest|GridroamPerfTest|GridroamApk) ;; *) echo "unknown copy: $NAME" >&2; exit 2;; esac
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"; SRC="${SNAP:-$ROOT}"; DST="$HOME/$NAME"
mkdir -p "$DST/Logs" "$DST/Assets" "$DST/Packages" "$DST/ProjectSettings"
rsync -a --delete --exclude '/_Recovery' --exclude '/_Recovery.meta' "$SRC/Assets/" "$DST/Assets/"
rsync -a --delete "$SRC/Packages/" "$DST/Packages/"
rsync -a --delete "$SRC/ProjectSettings/" "$DST/ProjectSettings/"
cp "$ROOT/remote_config.json" "$DST/"
mkdir -p "$DST/Docs"; rsync -a "$ROOT/Docs/" "$DST/Docs/"
if [ ! -d "$DST/Library" ]; then rsync -a "$ROOT/Library/" "$DST/Library.part/" && mv "$DST/Library.part" "$DST/Library"; fi
sed -i '' "s/^  companyName:.*/  companyName: $NAME/" "$DST/ProjectSettings/ProjectSettings.asset"
grep -q "^  companyName: $NAME\$" "$DST/ProjectSettings/ProjectSettings.asset" || { echo "companyName NOT changed" >&2; exit 1; }
echo "synced $DST"
