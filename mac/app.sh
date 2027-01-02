#!/bin/bash
# 창과 화면을 만들고, out에 있는 엔진(애플 실리콘, 인텔)과 함께 Toneko.app으로 묶는다. 엔진은 build.sh가 먼저 만든다
set -euo pipefail
cd "$(dirname "$0")"
version="$(sed -n 's/.*AssemblyVersion("\([0-9]*\.[0-9]*\.[0-9]*\).*/\1/p' ../ui/start.cs | head -1)"; app="out/Toneko.app"; bin="$app/Contents/MacOS"; res="$app/Contents/Resources"; rack="$app/Contents/Helpers/Toneko Rack.app"
archs=(); for a in arm64 x86_64; do if [ -f "out/$a/toneko-engine" ]; then archs+=("$a"); fi; done
[ ${#archs[@]} -gt 0 ] || { echo "Run build.sh first."; exit 1; }
if grep -n 'InteropServices\.Marshal\.' ../ui/*.cs; then echo "Write Marshal alone: the Mac version uses its own (ui/skia.cs), and the system one crashes here."; exit 1; fi
rm -rf "$app" out/ui; mkdir -p "$bin" "$res/files" "$rack/Contents/MacOS"

# 화면: CPU마다 만들어 하나로 합친다. 애플 실리콘 맥에서 인텔용도 만들 수 있다
for a in "${archs[@]}"; do
  rid=osx-arm64; if [ "$a" = x86_64 ]; then rid=osx-x64; fi
  dotnet publish app/Toneko.csproj -c Release -r "$rid" -o "out/ui/$a" --nologo -v quiet ${SYMBOLS:+-p:StripSymbols=false}   # SYMBOLS: 어디에 시간을 쓰는지 잴 때 이름이 보이게
done
join() { local to="$1"; shift; if [ $# -gt 1 ]; then lipo -create "$@" -output "$to"; else cp "$1" "$to"; fi; }
join "$bin/Toneko" $(for a in "${archs[@]}"; do echo "out/ui/$a/Toneko"; done)
join "$bin/toneko-engine" $(for a in "${archs[@]}"; do echo "out/$a/toneko-engine"; done)
join "$rack/Contents/MacOS/Toneko Rack" $(for a in "${archs[@]}"; do echo "out/$a/toneko-rack"; done)   # 플러그인은 따로 도는 이 프로그램이 연다
for l in libSkiaSharp libHarfBuzzSharp; do cp "out/ui/${archs[0]}/$l.dylib" "$bin/"; lipo -info "$bin/$l.dylib"; done

# 글꼴, 아이콘, 저작권 글
cp ../web/*.ttf ../web/LICENSE_* "$res/files/"
cp ../engine-rs/av/COPYING.GPLv3 "$res/files/LICENSE"; cp ../engine-rs/av/COPYING.LGPLv3 "$res/files/LICENSE_FFMPEG"; cp ../engine-rs/csrc/soxr/LICENCE "$res/files/LICENSE_SOXR"
for p in skiasharp/4.159.0 harfbuzzsharp/15.0.0.100; do for f in LICENSE.txt THIRD-PARTY-NOTICES.txt; do if [ -f "$HOME/.nuget/packages/$p/$f" ]; then cp "$HOME/.nuget/packages/$p/$f" "$res/files/$(echo "${p%%/*}" | tr a-z A-Z)_$f"; fi; done; done
cargo metadata --format-version 1 --locked --manifest-path ../engine-rs/Cargo.toml | python3 -c '
import json, os, sys, glob
for p in json.load(sys.stdin)["packages"]:
    if p["name"] == "toneko-engine": continue
    print("=====", p["name"], p["version"], p["license"], "=====\n")
    for f in sorted(glob.glob(os.path.dirname(p["manifest_path"]) + "/*")):
        if os.path.isfile(f) and os.path.basename(f).upper().startswith(("LICEN", "COPY", "UNLICENSE")): print(open(f, encoding="utf-8", errors="replace").read(), "\n")
' > "$res/files/LICENSE_ENGINE"
set="$(mktemp -d)/Toneko.iconset"; mkdir "$set"; sips -s format png ../icon.ico --out "$set/all.png" >/dev/null
for s in 16 32 128 256; do sips -z $s $s "$set/all.png" --out "$set/icon_${s}x${s}.png" >/dev/null; done; for s in 16 128; do sips -z $((s * 2)) $((s * 2)) "$set/all.png" --out "$set/icon_${s}x${s}@2x.png" >/dev/null; done
rm "$set/all.png"; iconutil -c icns "$set" -o "$res/Toneko.icns"
sed "s/VERSION/$version/" app/Info.plist > "$app/Contents/Info.plist"; sed "s/VERSION/$version/" app/Rack.plist > "$rack/Contents/Info.plist"; plutil -lint "$app/Contents/Info.plist" "$rack/Contents/Info.plist"

chmod +x "$bin/Toneko" "$bin/toneko-engine" "$rack/Contents/MacOS/Toneko Rack"; codesign --force --sign - "$rack"
for f in libSkiaSharp.dylib libHarfBuzzSharp.dylib toneko-engine Toneko; do codesign --force --sign - "$bin/$f"; done; codesign --force --sign - "$app"   # 애플 개발자 서명은 아니다
codesign --verify --deep "$app"; lipo -info "$bin/Toneko"; du -sh "$app"
give="out/Toneko for Mac"; rm -rf "$give" out/Toneko-Mac.zip; mkdir "$give"; ditto "$app" "$give/Toneko.app"; sed "s/VERSION/$version/" app/README.txt > "$give/README.txt"
ditto -c -k --keepParent "$give" out/Toneko-Mac.zip; rm -rf "$give"; shasum -a 256 out/Toneko-Mac.zip
