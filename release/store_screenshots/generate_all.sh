#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RAW_DIR="$SCRIPT_DIR/raw"

if [ ! -d "$RAW_DIR" ] || [ "$(ls -1 "$RAW_DIR"/*.png 2>/dev/null | wc -l | tr -d " ")" -lt 12 ]; then
  echo "Ham 1920x1080 ekran görüntüleri eksik ($RAW_DIR)."
  echo "Unity ile çek:"
  echo "  -botMode storeshots (GridroamBotPlaytest.StoreShots.cs), then copy the pictures from Logs/StoreShots to raw/"
  exit 1
fi

python3 "$SCRIPT_DIR/generate_store_posters.py" --lang tr
python3 "$SCRIPT_DIR/generate_store_posters.py" --lang en
echo "=== Tüm TR & EN App Store / Google Play mağaza görselleri hazır! ==="
