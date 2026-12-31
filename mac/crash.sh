#!/bin/bash
# 앱이 저절로 꺼졌을 때 macOS가 남긴 충돌 보고서에서 원인만 뽑아 적는다. crash.sh <실행 파일> <dSYM> <보고서를 둘 곳>
sleep 6; app="$1"; sym="$2"; to="$3"
f="$(ls -t "$HOME/Library/Logs/DiagnosticReports/"Toneko*.ips /Library/Logs/DiagnosticReports/Toneko*.ips 2>/dev/null | head -1)"
[ -n "$f" ] || { echo "no crash report"; exit 0; }
cp "$f" "$to/"; mv "$f" "$f.seen" 2>/dev/null
python3 - "$to/$(basename "$f")" "$app" "$sym" <<'PY'
import json, os, subprocess, sys
text = open(sys.argv[1], encoding="utf-8", errors="replace").read(); body = json.loads(text[text.index("\n"):])
print("exception:", body.get("exception")); print("termination:", body.get("termination")); print("notes:", json.dumps(body.get("asi"), ensure_ascii=False))
images = body["usedImages"]; at = body.get("faultingThread", 0)
def names(frames):
    mine = [f for f in frames if images[f["imageIndex"]].get("name") == "Toneko"]; got = {}
    if mine and os.path.isdir(sys.argv[3]):
        base = images[mine[0]["imageIndex"]]["base"]; dwarf = sys.argv[3] + "/Contents/Resources/DWARF/" + os.listdir(sys.argv[3] + "/Contents/Resources/DWARF")[0]
        out = subprocess.run(["atos", "-o", dwarf, "-l", hex(base)] + [hex(base + f["imageOffset"]) for f in mine], capture_output=True, text=True).stdout.splitlines(); got = {id(f): s for f, s in zip(mine, out)}
    return got
for i, t in enumerate(body["threads"]):
    if i != at and not t.get("queue") == "com.apple.main-thread": continue
    print("thread", i, t.get("name", ""), t.get("queue", ""), "<- crashed" if i == at else ""); fr = t["frames"][:30]; got = names(fr)
    for f in fr: print("   ", images[f["imageIndex"]].get("name", "?"), got.get(id(f)) or f.get("symbol", hex(f["imageOffset"])), "+", f.get("symbolLocation", ""))
PY
