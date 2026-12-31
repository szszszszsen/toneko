#!/bin/bash
# out/Toneko.app에서 한 CPU의 것만 남긴다: only.sh x86_64. 애플 실리콘 맥에서 Rosetta로 인텔용을 시험할 때 쓴다
set -euo pipefail
cd "$(dirname "$0")/out/Toneko.app/Contents"
find MacOS Helpers -type f | while IFS= read -r f; do
  if lipo -info "$f" >/dev/null 2>&1; then lipo -thin "$1" "$f" -output "$f.one"; chmod +x "$f.one"; mv "$f.one" "$f"; fi
done
codesign --force --sign - "Helpers/Toneko Rack.app"
for f in libSkiaSharp.dylib libHarfBuzzSharp.dylib toneko-engine Toneko; do codesign --force --sign - "MacOS/$f"; done; codesign --force --sign - ..
if [ "$1" != "$(uname -m)" ]; then arch "-$1" /usr/bin/true || softwareupdate --install-rosetta --agree-to-license; fi
lipo -info MacOS/* "Helpers/Toneko Rack.app/Contents/MacOS/Toneko Rack"
