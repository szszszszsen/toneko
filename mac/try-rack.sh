#!/bin/bash
# 묶은 앱의 엔진과 랙을 이 맥에서 써 본다: 작은 시험용 플러그인(testfx.rs)을 만들어 try-rack.py로 돌린다. 그림은 out/rack에 남는다
set -euo pipefail
cd "$(dirname "$0")"
d="$(mktemp -d)"; to="$PWD/out/rack"; rm -rf "$to"; mkdir -p "$to"; fx="$d/fx/Toneko Test.vst3/Contents"; mkdir -p "$fx/MacOS"
arch="${TRY_ARCH:-$(uname -m)}"; target=aarch64-apple-darwin; if [ "$arch" = x86_64 ]; then target=x86_64-apple-darwin; rustup target add "$target"; fi
rustc --edition 2021 -O --target "$target" --crate-type cdylib -o "$fx/MacOS/Toneko Test" testfx.rs
cat > "$fx/Info.plist" <<'XML'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict><key>CFBundleExecutable</key><string>Toneko Test</string><key>CFBundleIdentifier</key><string>com.senjou.toneko.test</string><key>CFBundlePackageType</key><string>BNDL</string><key>CFBundleVersion</key><string>1</string></dict></plist>
XML
codesign --force --sign - "$d/fx/Toneko Test.vst3"
bad=0; python3 try-rack.py "$PWD/out/Toneko.app/Contents/MacOS/toneko-engine" "$d/fx" "$d/work" "$to/window.png" 2>&1 | tee "$to/log.txt" || bad=1
cp "$d/work/testfx.txt" "$to/" 2>/dev/null || true; tail -n 30 "$d/work/home/log.txt" 2>/dev/null || true
ls -t ~/Library/Logs/DiagnosticReports 2>/dev/null | grep -i toneko | head -5 || true   # 죽은 기록이 남았는지
rm -rf "$d"; exit $bad
