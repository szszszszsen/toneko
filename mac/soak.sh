#!/bin/bash
# 오래 켜 둘 때 메모리가 늘어나는지 잰다: soak.sh <분>. 두 앱을 함께 켠다. 하나(나눠 주는 앱 그대로)는 커버가 있는 곡들을 되풀이해 재생하기만 하고,
# 다른 하나(시험 코드가 든 앱)는 재생하면서 모든 테마와 창 크기를 차례로 바꾸기를 되풀이한다. 바꾸는 쪽은 한 바퀴를 돌고 처음 모습으로 돌아왔을 때마다 잰다
set -uo pipefail
cd "$(dirname "$0")"
min="${1:-60}"; to="$PWD/out/soak"; d="$(mktemp -d)"; rm -rf "$to" out/probe; mkdir -p "$to" out/probe "$d/songs"; bad=0
rid=osx-arm64; if [ "${TRY_ARCH:-$(uname -m)}" = x86_64 ]; then rid=osx-x64; fi
dotnet publish app/Toneko.csproj -c Release -r "$rid" -p:Probe=true -o out/probe/ui --nologo -v quiet || exit 1
cp -R out/Toneko.app out/probe/Toneko.app; app="$PWD/out/probe/Toneko.app"; cp out/probe/ui/Toneko "$app/Contents/MacOS/Toneko"; codesign --force --sign - "$app/Contents/MacOS/Toneko"; codesign --force --sign - "$app"
python3 soak-songs.py "$d/songs" || exit 1; ls -l "$d/songs" | head -4
foot() { sudo -n footprint -p "$1" 2>/dev/null || footprint -p "$1" 2>/dev/null; }
size() { foot "$1" | sed -nE 's/.*Footprint: ([0-9.]+) ([KMG])B.*/\1 \2/p' | head -1 | awk '{print int($2=="G" ? $1*1024 : $2=="K" ? $1/1024 : $1)}'; }
engine() { local p; p="$(pgrep -f "toneko-engine.*$d/$1" | head -1)"; [ -n "$p" ] && size "$p"; }
start() { mkdir -p "$d/$1"; printf 'volume=5\nmode=repeat\ntheme=pink\n' > "$d/$1/ui.txt"; env TONEKO_HOME="$d/$1" TONEKO_TRY="big tell" ${3:+TONEKO_SOAK=$3} "$2/Contents/MacOS/Toneko" "$d"/songs/*.wav >"$to/$1.txt" 2>&1 & }
start steady "$PWD/out/Toneko.app"; A=$!; sleep 8; start changing "$app" 1; B=$!
parts() { foot "$A" > "$to/steady-$1.txt"; foot "$B" > "$to/changing-$1.txt"; }
a=(); b=(); ea=(); seen=0; next=60; SECONDS=0; early=$((min >= 20 ? 300 : 120)); took=0
while [ $SECONDS -lt $((min * 60)) ]; do
  sleep 3; kill -0 $A 2>/dev/null || { echo "FAIL the steady app is gone at $SECONDS s"; bad=1; break; }; kill -0 $B 2>/dev/null || { echo "FAIL the changing app is gone at $SECONDS s"; bad=1; break; }
  n="$(grep -c '^CYCLE' "$to/changing.txt")"; if [ "$n" -gt "$seen" ]; then seen=$n; b+=("$(size $B)"); fi
  if [ $SECONDS -ge $next ]; then next=$((next + 60)); a+=("$(size $A)"); ea+=("$(engine steady)"); echo "$((SECONDS / 60)) min: steady ${a[${#a[@]}-1]} MB (engine ${ea[${#ea[@]}-1]}), changing after $seen rounds ${b[*]:(-1)} MB (engine $(engine changing)) | steady$(grep 'Skia holds' "$to/steady.txt" | tail -1 | sed 's/.* s://') | changing$(grep 'Skia holds' "$to/changing.txt" | tail -1 | sed 's/.* s://')"; fi
  if [ $took = 0 ] && [ $SECONDS -ge $early ]; then took=1; parts early; fi
done
parts late; screencapture -x "$to/end.png"
echo "steady, every minute: ${a[*]}"; echo "steady engine: ${ea[*]}"; echo "changing, every round: ${b[*]}"; grep -v 'Skia holds' "$to/changing.txt" | tail -4; grep -v 'Skia holds' "$to/steady.txt" | tail -3
# 처음(자리 잡은 뒤의 셋)과 끝(마지막 셋)의 가운데 값을 견준다
judge() { python3 - "$@" <<'PY'
import statistics, sys
name, skip, most, *v = sys.argv[1:]; v = [int(x) for x in v if x.isdigit()]; skip = int(skip)
if len(v) < skip + 6: print(f"{name}: too short to judge {v}"); sys.exit(0)
a, z = statistics.median(v[skip:skip + 3]), statistics.median(v[-3:]); n = len(v) - skip; x = range(n); m = (n - 1) / 2; w = v[skip:]; slope = sum((i - m) * (y - sum(w) / n) for i, y in zip(x, w)) / sum((i - m) ** 2 for i in x)
ok = z - a <= int(most); print("ok  " if ok else "FAIL", f"{name}: {a:.0f} MB -> {z:.0f} MB, highest {max(v)}, {slope:+.2f} MB each time"); sys.exit(not ok)
PY
}
judge steady 3 20 "${a[@]}" || bad=1; judge "steady engine" 3 20 "${ea[@]}" || bad=1; judge changing 2 20 "${b[@]}" || bad=1
for n in steady changing; do for w in early late; do echo "--- $n $w"; grep -E ' (MB|KB) ' "$to/$n-$w.txt" | head -9; done; done
kill -TERM $A $B 2>/dev/null; sleep 2; kill -KILL $A $B 2>/dev/null; wait 2>/dev/null; rm -rf "$d"; [ $bad = 0 ] && echo "ALL OK"; exit $bad
