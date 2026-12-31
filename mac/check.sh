#!/bin/bash
# 방금 만든 엔진이 이 맥에서 도는지 본다: 만들어 낸 소리(128 BPM)를 분석하고, 소리 장치가 있으면 틀어 본다
set -euo pipefail
e="${1:-}"; if [ -n "$e" ]; then e="$PWD/$e"; fi
cd "$(dirname "$0")"
e="${e:-out/$(uname -m)/toneko-engine}"; d="$(mktemp -d)"
python3 - "$d" <<'PY'
import math, random, struct, sys, wave
random.seed(1)
def song(name, rate, sec, bpm):
    beat = 60 / bpm; out = bytearray()
    for i in range(int(rate * sec)):
        t = i / rate; b = t % beat; h = t % (beat / 2)
        k = math.sin(2 * math.pi * (50 * b + 6 * (1 - math.exp(-b * 30)))) * math.exp(-b * 9) * .7
        n = random.uniform(-1, 1) * math.exp(-h * 60) * .15
        c = .12 * math.sin(2 * math.pi * [220, 174.6, 130.8, 196][int(t / beat / 4) % 4] * t)
        v = int(max(-1, min(1, k + n + c)) * 32767); out += struct.pack("<hh", v, v)
    with wave.open(f"{sys.argv[1]}/{name}.wav", "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(rate); w.writeframes(bytes(out))
song("a 44100", 44100, 40, 128); song("b 48000", 48000, 40, 128)
PY
TONEKO_TRY=12 TONEKO_VOLUME=0.1 "$e" --play "$d/a 44100.wav" "$d/b 48000.wav" </dev/null | tr '\r' '\n' | tee "$d/log.txt" | grep -E '^(Toneko|Device|Playing|Message|Analysis|Dropout)' || true
rm -f "$d"/*.wav
[ "$(sort -u "$d/log.txt" | grep -cE 'Analysis: .*BPM 128(\.0)? ')" = 2 ] || { echo "The analysis did not find 128 BPM."; exit 1; }
echo "check OK"
