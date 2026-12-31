#!/bin/bash
# 묶은 앱을 이 맥에서 실제로 켜 본다: 만들어 낸 곡을 넘겨 재생하게 하고, 화면을 찍고, 꺼지지 않았는지와 쓰는 양을 본다. 그림은 out/try에 남는다
set -uo pipefail
cd "$(dirname "$0")"
app="$PWD/out/Toneko.app/Contents/MacOS/Toneko"; d="$(mktemp -d)"; to="$PWD/out/try"; rm -rf "$to"; mkdir -p "$to"; bad=0
python3 - "$d" <<'PY'
import math, struct, sys, wave
for name, bpm, f in (("Paper Lanterns", 128, 220), ("Night Bus", 120, 262), ("Afterimage", 140, 330)):
    r = 44100; out = bytearray()
    for i in range(r * 30):
        t = i / r; b = (t * bpm / 60) % 1; v = int((0.5 * math.exp(-b * 18) * math.sin(2 * math.pi * 55 * t) + 0.1 * math.sin(2 * math.pi * f * t)) * 20000); out += struct.pack("<hh", v, v)
    w = wave.open(f"{sys.argv[1]}/{name}.wav", "wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(r); w.writeframes(bytes(out)); w.close()
PY
sw_vers; system_profiler SPDisplaysDataType | grep -E 'Chipset|Metal|Resolution' || true
# 켜 둔 앱의 창과, 찍은 그림이 비어 있지 않은지(색의 수)를 글로 적는다
cat > "$d/look.swift" <<'SWIFT'
import AppKit
let pid = Int32(CommandLine.arguments[1])!
for w in (CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []) where (w[kCGWindowOwnerPID as String] as? Int32) == pid {
    print("window:", w[kCGWindowName as String] ?? "(no name)", w[kCGWindowBounds as String] ?? "", "layer", w[kCGWindowLayer as String] ?? "")
}
if let i = NSImage(contentsOfFile: CommandLine.arguments[2]), let c = i.cgImage(forProposedRect: nil, context: nil, hints: nil) {
    let b = NSBitmapImageRep(cgImage: c); var seen = Set<Int>()
    for y in stride(from: 0, to: b.pixelsHigh, by: 5) { for x in stride(from: 0, to: b.pixelsWide, by: 5) { if let k = b.colorAt(x: x, y: y) { seen.insert(Int(k.redComponent * 31) << 10 | Int(k.greenComponent * 31) << 5 | Int(k.blueComponent * 31)) } } }
    print("picture:", b.pixelsWide, "x", b.pixelsHigh, "colours", seen.count)
}
SWIFT
swiftc -O -o "$d/look" "$d/look.swift" || bad=1
run() {   # 이름, 기다릴 초, 테마, Metal을 끌지
  local name="$1" sec="$2" theme="$3" soft="${4:-}" pid
  mkdir -p "$d/$name"; printf 'volume=5\ntheme=%s\n' "$theme" > "$d/$name/ui.txt"; export TONEKO_HOME="$d/$name"; if [ -n "$soft" ]; then export TONEKO_SOFT=1; else unset TONEKO_SOFT; fi
  "$app" "$d"/*.wav >"$to/$name.txt" 2>&1 &
  pid=$!; sleep "$sec"; echo "--- $name"; screencapture -x "$to/$name.png" || echo "no screen picture"
  if kill -0 $pid 2>/dev/null; then ps -o %cpu=,rss= -p $pid | awk '{printf "running, cpu %s%%, memory %d MB\n", $1, $2/1024}'; "$d/look" $pid "$to/$name.png" | tee "$to/$name-window.txt"; grep -q "// Toneko" "$to/$name-window.txt" || { echo "THE TITLE HAS NO SONG"; bad=1; }; else echo "THE APP STOPPED"; bad=1; fi
  kill -TERM $pid 2>/dev/null; sleep 3; kill -KILL $pid 2>/dev/null; wait $pid 2>/dev/null; pgrep -lf "$d/$name" && echo "the engine is still running"
  cp "$d/$name/log.txt" "$to/$name-engine.txt" 2>/dev/null; head -c 3000 "$to/$name.txt"; echo "engine:"; head -c 1500 "$to/$name-engine.txt"; ls "$d/$name" "$d/$name/library" 2>/dev/null | tr '\n' ' '; echo
}
run metal 25 pink; run respect 12 respect; run no-metal 12 pink soft
rm -rf "$d"; exit $bad
