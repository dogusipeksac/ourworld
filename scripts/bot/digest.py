#!/usr/bin/env python3
"""Short digest of bot runs: digest.py <label>...  Prints problem notes and game errors, without the Unity Search exception."""
import re, sys
from pathlib import Path
R = Path(__file__).resolve().parents[2] / "Logs/Omni/runs"
for label in sys.argv[1:]:
    d = R / label; reps = [p for p in d.glob("*Report.txt")]
    print(f"===== {label}: {'NO REPORT' if not reps else ''}")
    for p in reps:
        head, _, issues = p.read_text(errors="replace").partition("---- issues ----")
        notes = head.partition("---- notes ----")[2].splitlines()
        bad = [n for n in notes if re.search(r"BUG|FAIL|STUCK|INCONCLUSIVE|FATAL|WARN|missing", n)]
        print(f"notes={len(notes)} problem={len(bad)}"); print("\n".join(b[:330] for b in bad[:45]))
        for it in issues.split("### ")[1:]:
            if "UnityEditor.Search" in it: continue
            print("ISSUE", " / ".join(l[:220] for l in it.splitlines()[:5]))
