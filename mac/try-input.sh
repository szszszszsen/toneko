#!/bin/bash
# 이 맥에서 마우스, 단축키, 한글 입력을 실제로 넣어 본다. 시험 코드(ui/probe.cs)가 든 앱을 따로 만들어 쓰고, 나눠 줄 앱은 건드리지 않는다. app.sh 다음에 돌린다
set -uo pipefail
cd "$(dirname "$0")"
to="$PWD/out/input"; app="$PWD/out/probe/Toneko.app"; d="$(mktemp -d)"; rm -rf "$to" out/probe; mkdir -p "$to" out/probe; bad=0
rid=osx-arm64; if [ "${TRY_ARCH:-$(uname -m)}" = x86_64 ]; then rid=osx-x64; fi
dotnet publish app/Toneko.csproj -c Release -r "$rid" -p:Probe=true -o out/probe/ui --nologo -v quiet || exit 1
cp -R out/Toneko.app "$app"; cp out/probe/ui/Toneko "$app/Contents/MacOS/Toneko"; codesign --force --sign - "$app/Contents/MacOS/Toneko"; codesign --force --sign - "$app"
python3 - "$d" <<'PY'
import math, struct, sys, wave
for name, bpm, f in (("Paper Lanterns", 128, 220), ("Night Bus", 120, 262), ("Afterimage", 140, 330)):
    r = 44100; out = bytearray()
    for i in range(r * 100):
        t = i / r; b = (t * bpm / 60) % 1; v = int((0.5 * math.exp(-b * 18) * math.sin(2 * math.pi * 55 * t) + 0.1 * math.sin(2 * math.pi * f * t)) * 20000); out += struct.pack("<hh", v, v)
    w = wave.open(f"{sys.argv[1]}/{name}.wav", "wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(r); w.writeframes(bytes(out)); w.close()
PY
pass() {   # 몇 번째. 가끔만 나는 문제를 잡으려고 되풀이한다
  local n="$1" home="$d/home$1" log="$to/input$1.txt" pid code i; echo "=== pass $n"
  mkdir "$home"; printf 'volume=20\ntheme=pink\n' > "$home/ui.txt"; export TONEKO_HOME="$home" TONEKO_SHOTS="$to"
  "$app/Contents/MacOS/Toneko" "$d"/*.wav >"$log" 2>&1 &
  pid=$!; for ((i = 0; i < 200; i++)); do kill -0 $pid 2>/dev/null || break; if grep -qE '^(ALL OK|[0-9]+ FAILED)$' "$log"; then sleep 5; break; fi; sleep 1; done
  cat "$log"
  if kill -0 $pid 2>/dev/null; then echo "FAIL the app did not close with Cmd+Q"; bad=1; screencapture -x "$to/stuck.png"; kill -KILL $pid; else wait $pid; code=$?; echo "the app closed (code $code)"; [ $code -eq 0 ] || { bad=1; bash crash.sh "$app/Contents/MacOS/Toneko" "$PWD/out/probe/ui/Toneko.dSYM" "$to"; }; fi
  if pgrep -lf "$home"; then echo "FAIL the engine is still running"; bad=1; pkill -f "$home"; fi
  grep -q '^ALL OK$' "$log" || bad=1; cp "$home/log.txt" "$to/engine$n.txt" 2>/dev/null; sleep 1
}
pass 1; pass 2
rm -rf "$d"; exit $bad
