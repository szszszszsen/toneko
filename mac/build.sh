#!/bin/bash
# 맥에서 엔진을 만든다: build.sh [arm64 또는 x86_64]. 적지 않으면 이 맥의 CPU용. out/<CPU>/toneko-engine에 둔다. 애플 실리콘 맥에서 인텔용도 만들 수 있다
# 두 CPU용을 하나로 합치고 묶는 것은 app.sh
set -euo pipefail
cd "$(dirname "$0")"
here="$PWD"; arch="${1:-$(uname -m)}"; work="$here/work/$arch"; version=8.1.3
export MACOSX_DEPLOYMENT_TARGET=11.0
target=aarch64-apple-darwin; if [ "$arch" = x86_64 ]; then target=x86_64-apple-darwin; fi
cross=(); if [ "$arch" != "$(uname -m)" ]; then cross=(--enable-cross-compile --target-os=darwin "--arch=$arch" "--cc=clang -arch $arch"); rustup target add "$target"; fi
mkdir -p "$work" "out/$arch"

# FFmpeg: Windows판과 같은 버전. 소리를 푸는 것과 커버 그림에 쓰는 것만 넣는다
if [ ! -f "$work/ffmpeg/lib/libavformat.a" ]; then
  cd "$work"
  curl -fsSL -o ffmpeg.tar.xz "https://ffmpeg.org/releases/ffmpeg-$version.tar.xz"
  shasum -a 256 ffmpeg.tar.xz
  if [ -f "$here/ffmpeg.sha256" ]; then echo "$(cat "$here/ffmpeg.sha256")  ffmpeg.tar.xz" | shasum -a 256 -c -; fi
  rm -rf src; mkdir src; tar xf ffmpeg.tar.xz -C src --strip-components 1
  cd src
  asm=(); if [ "$arch" = x86_64 ] && ! command -v nasm >/dev/null; then asm=(--disable-x86asm); fi
  ./configure --prefix="$work/ffmpeg" --enable-static --disable-shared --enable-pic --disable-programs --disable-doc --disable-debug \
    --disable-autodetect --enable-zlib --disable-avdevice --disable-avfilter --disable-network --disable-hwaccels --disable-muxers \
    --disable-encoders --enable-encoder=mjpeg --extra-cflags="-mmacosx-version-min=11.0" ${asm[@]+"${asm[@]}"} ${cross[@]+"${cross[@]}"} >/dev/null
  make -j"$(sysctl -n hw.ncpu)" >/dev/null
  make install >/dev/null
  cp COPYING.LGPLv2.1 "$work/ffmpeg/"
  cd "$here"
fi

export TONEKO_FFMPEG="$work/ffmpeg" CARGO_TARGET_DIR="$work/rust"
export RUSTFLAGS="--remap-path-prefix=$(cd .. && pwd)=toneko --remap-path-prefix=$HOME=~"
cargo build --release --locked --manifest-path ../engine-rs/Cargo.toml --features rack --target "$target"
cp "$CARGO_TARGET_DIR/$target/release/toneko-engine" "$CARGO_TARGET_DIR/$target/release/toneko-rack" "out/$arch/"
for f in toneko-engine toneko-rack; do if otool -L "out/$arch/$f" | tail -n +2 | grep -vE '^\s+(/usr/lib/|/System/)'; then echo "$f needs a library that is not part of macOS."; exit 1; fi; done
file "out/$arch/toneko-engine" "out/$arch/toneko-rack"
