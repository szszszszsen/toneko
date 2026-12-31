#!/bin/bash
# 재생 중에 메모리를 얼마나 쓰는지 잰다. 활성 상태 보기와 같은 값(footprint)이라 그래픽 메모리도 들어간다. 이 맥의 화면은 작으므로 레티나 맥북만큼 크게 그리게 한다
set -uo pipefail
cd "$(dirname "$0")"
app="$PWD/out/Toneko.app/Contents/MacOS/Toneko"; d="$(mktemp -d)"; to="$PWD/out/memory"; rm -rf "$to"; mkdir -p "$to"; bad=0
python3 - "$d/song.wav" <<'PY'
import math, struct, sys, wave
r = 44100; bar = bytearray()
for i in range(r * 2):
    t = i / r; b = (t * 2) % 1; bar += struct.pack("<hh", *[int((0.5 * math.exp(-b * 18) * math.sin(2 * math.pi * 55 * t) + 0.1 * math.sin(2 * math.pi * f * t)) * 20000) for f in (220, 331)])
w = wave.open(sys.argv[1], "wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(r); w.writeframes(bytes(bar) * 200); w.close()
PY
swift - <<'SWIFT' || true
import Metal
print("Metal:", MTLCreateSystemDefaultDevice()?.name ?? "none")
SWIFT
foot() { sudo -n footprint -p "$1" 2>/dev/null || footprint -p "$1" 2>/dev/null; }
size() { foot "$1" | sed -nE 's/.*Footprint: ([0-9.]+) ([KMG])B.*/\1 \2/p' | head -1 | awk '{print int($2=="G" ? $1*1024 : $2=="K" ? $1/1024 : $1)}'; }
used() { ps -o time= -p "$1" | awk -F: '{s=0; for(i=1;i<=NF;i++) s=s*60+$i; print s}'; }   # 지금까지 쓴 CPU 초
last=0; grew=0
run() {   # 이름, 시험할 것, 테마, 더 줄 환경 변수
  local name="$1" what="$2" theme="$3" pid all="" early=0 c0=0 c1=0; shift 3
  mkdir -p "$d/$name"; printf 'volume=5\ntheme=%s\n' "$theme" > "$d/$name/ui.txt"
  env "$@" TONEKO_HOME="$d/$name" TONEKO_TRY="$what" "$app" "$d/song.wav" >"$to/$name.txt" 2>&1 &
  pid=$!; for i in $(seq "$long"); do sleep 5; last="$(size $pid)"; all="$all $last"; [ "$i" = 1 ] && c0=$(used $pid); [ "$i" = 4 ] && early="${last:-0}"; done; c1=$(used $pid); grew=$((${last:-9999} - early))
  echo "=== $name: app$all MB, engine $(pgrep -f "toneko-engine.*$d/$name" | while read p; do size $p; done | tr '\n' ' ')MB, cpu $(echo "$c0 $c1 $long" | awk '{printf "%.1f", ($2-$1)/(($3-1)*5)*100}') %"
  foot $pid > "$to/$name-parts.txt"; grep -E 'MB|GB' "$to/$name-parts.txt" | head -12; grep Skia "$to/$name.txt" | tail -1
  kill -TERM $pid 2>/dev/null; sleep 2; kill -KILL $pid 2>/dev/null; wait $pid 2>/dev/null
}
long=5; if [ -n "${COMPARE:-}" ]; then run before "big hoard tell" pink A=1
  for v in 96 48 24; do run "cache$v" "big tell cache=$v" pink A=1; done; fi
check() { echo "$1: $last MB, grew $grew MB"; [ "${last:-9999}" -le "${MOST:-260}" ] && [ "$grew" -le "${GROW:-15}" ] || { echo "TOO MUCH MEMORY"; bad=1; }; }   # 20초 뒤로는 늘지 않아야 한다
long="${LONG:-36}"; run now "big tell" pink A=1; check now
long=9; run now-respect "big tell" respect A=1; check now-respect
rm -rf "$d"; exit $bad
