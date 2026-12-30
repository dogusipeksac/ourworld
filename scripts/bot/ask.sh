#!/bin/bash
# ask.sh <name> <minutes> [conversation id]: sends Logs/ask/<name>.txt to the coder (sandboxed auto mode, code only) and prints the answer
cd "$(dirname "$0")/../.." || exit 1; D=Logs/ask
/Applications/Gemini.app/Contents/Helpers/agy -p "$(cat $D/$1.txt)

ORTAK KURALLAR: Yalnızca kod yaz. Unity, git, rsync, emülatör çalıştırma; BypassSandbox isteme; derleme, test ve commit Claude'da. Soru sorma. .unity sahnelerini, release/, ProjectSettings, Packages dosyalarını değiştirme. Kök nedeni kodda bulup düzelt; testi gevşetme, uyarıyı susturma, özelliği/NPC'yi/kaliteyi azaltma. İstenmeyen dosyaya dokunma. Emin olamadığın maddede kodu değiştirme, nedenini yaz. Sonunda madde madde kısa özet: kök neden, değişen dosya, nasıl doğrulanır." --mode auto --model gemini-4-neon-high ${3:+--conversation "$3"} --print-timeout "${2}m" --output-format json < /dev/null > $D/$1.json 2> $D/$1.err
python3 -I -c "
import json,sys;d=json.load(open('$D/$1.json'));print(d['status'],round(d['duration_seconds']),d['conversation_id'],d.get('error'));print(d['response'][-3500:])"; git status --short | head -40; git diff --stat | tail -15
