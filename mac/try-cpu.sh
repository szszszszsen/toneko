#!/bin/bash
# 재생 중에 CPU를 어디에 쓰는지 잰다. app.sh를 SYMBOLS=1로 돌려 이름이 남은 앱이어야 한다. 화면은 try-memory.sh처럼 레티나 크기로 그린다
set -uo pipefail
cd "$(dirname "$0")"
app="$PWD/out/Toneko.app/Contents/MacOS/Toneko"; d="$(mktemp -d)"; to="$PWD/out/cpu"; rm -rf "$to"; mkdir -p "$to"
python3 - "$d/song.wav" <<'PY'
import math, random, struct, sys, wave
r = 44100; random.seed(1); bar = bytearray()   # 좌우가 다르고 잡음이 섞여 점과 막대가 넓게 퍼지는 소리
for i in range(r * 4):
    t = i / r; b = (t * 2) % 1; kick = 0.45 * math.exp(-b * 18) * math.sin(2 * math.pi * 55 * t); hat = 0.15 * math.exp(-((t * 4) % 1) * 9)
    bar += struct.pack("<hh", *[int((kick + hat * random.uniform(-1, 1) + 0.12 * math.sin(2 * math.pi * f * t) + 0.08 * math.sin(2 * math.pi * f * 5.02 * t)) * 26000) for f in (220, 277)])
w = wave.open(sys.argv[1], "wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(r); w.writeframes(bytes(bar) * 30); w.close()
PY
used() { ps -o time= -p "$1" | awk -F: '{s=0; for(i=1;i<=NF;i++) s=s*60+$i; print s}'; }
run() {   # 이름, 테마, 시험할 것
  mkdir -p "$d/$1"; printf 'volume=5\ntheme=%s\n' "$2" > "$d/$1/ui.txt"
  TONEKO_HOME="$d/$1" TONEKO_TRY="big tell $3" "$app" "$d/song.wav" >"$to/$1.txt" 2>&1 &
  local pid=$! c0 c1; sleep 16; c0=$(used $pid); sleep 15; c1=$(used $pid)   # 분석이 끝난 뒤의 15초
  echo "=== $1: cpu $(echo "$c0 $c1" | awk '{printf "%.1f", ($2-$1)/15*100}') %   $(grep Skia "$to/$1.txt" | tail -1)"
  if [ -n "${4:-}" ]; then sample $pid 6 -mayDie -file "$to/$1-sample.txt" >/dev/null 2>&1; python3 - "$to/$1-sample.txt" <<'PY'
import re, sys
at = None; n = 0
for l in open(sys.argv[1], errors="replace"):
    l = l.rstrip()
    if l.startswith("Call graph"): at = 1; continue
    if l.startswith("Total number in stack"): at = 2; print("--- by function")
    if l.startswith("Sort by top"): at = 3; print("--- top of stack")
    if l.startswith("Binary Images"): break
    if not at: continue
    m = re.match(r"[ +!:|]*(\d+) ", l) if at < 3 else re.search(r"(\d+)$", l)
    if m and int(m[1]) >= (28 if at < 3 else 25) and "???" not in l and n < 170: n += 1; print(re.sub(r"\s+\[0x[0-9a-f,x.]+\]|\(in (Toneko|lib\w+\.dylib|[\w.]+)\)|load address \S+", "", l)[:190])
PY
  fi
  kill -TERM $pid 2>/dev/null; sleep 1; kill -KILL $pid 2>/dev/null; wait $pid 2>/dev/null
}
run pink pink "" 1; run respect respect ""
# 화면을 한 장씩 찍어 기록에 남긴다. 그래픽 카드가 그린 모습은 이 맥에서만 볼 수 있다
for t in pink dive; do
  mkdir -p "$d/look-$t"; printf 'volume=5\ntheme=%s\n' "$t" > "$d/look-$t/ui.txt"; TONEKO_HOME="$d/look-$t" "$app" "$d/song.wav" >/dev/null 2>&1 & pid=$!
  sleep 13; screencapture -x "$d/$t.png"; kill -TERM $pid; sleep 1; kill -KILL $pid 2>/dev/null; wait $pid 2>/dev/null
  sips -s format jpeg -s formatOptions 85 "$d/$t.png" --out "$to/$t.jpg" >/dev/null; echo "PICTURE $t"; base64 -i "$to/$t.jpg" | fold -w 4000 | sed 's/^/B64 /'
done
rm -rf "$d"
