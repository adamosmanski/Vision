#!/usr/bin/env bash
set -euo pipefail

TARGET="${1:-all}"
VERSION="${FFMPEG_VERSION:-6.1.2}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
WORK="$ROOT/artifacts/ffmpeg"
OUT="$ROOT/third_party/ffmpeg"
TARBALL="$WORK/ffmpeg-$VERSION.tar.xz"

case "$TARGET" in
    linux|windows|all) ;;
    *) echo "Usage: bash scripts/linux/build-ffmpeg.sh [linux|windows|all]" >&2; exit 2 ;;
esac

need() {
    if ! command -v "$1" >/dev/null 2>&1; then
        echo "Missing $1. Install the build tools first (Debian/Ubuntu):" >&2
        echo "    sudo apt install build-essential nasm pkg-config curl xz-utils mingw-w64" >&2
        exit 1
    fi
}

need make
need nasm
need curl
need pkg-config

COMMON=(
    --disable-everything
    --disable-programs
    --disable-doc
    --disable-avdevice
    --disable-avformat
    --disable-avfilter
    --disable-swresample
    --disable-swscale
    --disable-network
    --disable-autodetect
    --disable-debug
    --enable-shared
    --disable-static
    --enable-decoder=h264
    --enable-parser=h264
)

mkdir -p "$WORK"
download() {
    curl -fL --retry 5 --retry-delay 5 --retry-all-errors --connect-timeout 30 -o "$TARBALL.part" "$1"
}

if [[ ! -f "$TARBALL" ]]; then
    if download "https://ffmpeg.org/releases/ffmpeg-$VERSION.tar.xz" \
        || download "https://github.com/FFmpeg/FFmpeg/archive/refs/tags/n$VERSION.tar.gz"; then
        mv "$TARBALL.part" "$TARBALL"
    else
        rm -f "$TARBALL.part"
        echo "Could not download FFmpeg $VERSION from ffmpeg.org or GitHub." >&2
        exit 1
    fi
fi

build() {
    local name="$1"
    shift
    local source="$WORK/source-$name"
    local install="$WORK/install-$name"
    rm -rf "$source" "$install"
    mkdir -p "$source"
    tar -xf "$TARBALL" -C "$source" --strip-components=1
    (
        cd "$source"
        ./configure --prefix="$install" "${COMMON[@]}" "$@"
        make -j"$(nproc)"
        make install
    )
}

notice() {
    local folder="$1"
    cp "$WORK/source-$2/COPYING.LGPLv2.1" "$folder/LICENSE-FFmpeg.txt"
    cat > "$folder/README-FFmpeg.txt" <<TEXT
FFmpeg $VERSION (libavcodec and libavutil), LGPL 2.1 or later.
Built by scripts/linux/build-ffmpeg.sh with only the H.264 decoder:
${COMMON[*]}
Source code: https://ffmpeg.org/releases/ffmpeg-$VERSION.tar.xz
TEXT
}

if [[ "$TARGET" == linux || "$TARGET" == all ]]; then
    build linux
    mkdir -p "$OUT/linux-x64"
    rm -f "$OUT/linux-x64/"*
    lib="$WORK/install-linux/lib"
    for name in libavcodec libavutil; do
        soname="$(basename "$(readlink -f "$lib/$name.so")" | sed -E 's/^(lib[a-z]+\.so\.[0-9]+).*/\1/')"
        cp -L "$lib/$name.so" "$OUT/linux-x64/$soname"
        strip --strip-unneeded "$OUT/linux-x64/$soname"
    done
    notice "$OUT/linux-x64" linux
    echo "Linux libraries:"
    ls -l "$OUT/linux-x64"
fi

if [[ "$TARGET" == windows || "$TARGET" == all ]]; then
    need x86_64-w64-mingw32-gcc
    build windows --target-os=mingw32 --arch=x86_64 --cross-prefix=x86_64-w64-mingw32- --extra-ldflags=-static-libgcc
    mkdir -p "$OUT/win-x64"
    rm -f "$OUT/win-x64/"*
    cp "$WORK/install-windows/bin/"avcodec-*.dll "$WORK/install-windows/bin/"avutil-*.dll "$OUT/win-x64/"
    x86_64-w64-mingw32-strip --strip-unneeded "$OUT/win-x64/"*.dll
    notice "$OUT/win-x64" windows
    echo "Windows libraries:"
    ls -l "$OUT/win-x64"
fi
