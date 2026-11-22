#!/usr/bin/env sh
# Optional complete rebuild of the bundled Windows x64 WEBP decoder on Linux.
# Requires make and the x86_64-w64-mingw32 GCC toolchain.
set -eu
cd "$(dirname "$0")"
source_dir="$(pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
cp libwebp-1.6.0.tar.gz "$work/"
cd "$work"
printf '%s\n' 'e4ab7009bf0629fd11982d4c2aa83964cf244cffba7347ecd39019a9e38c4564  libwebp-1.6.0.tar.gz' | sha256sum -c -
tar xf libwebp-1.6.0.tar.gz
cd libwebp-1.6.0
./configure --host=x86_64-w64-mingw32 CC=x86_64-w64-mingw32-gcc \
  --disable-shared --enable-static --disable-threading \
  --disable-sse4.1 --disable-sse2 --disable-neon --disable-gl --disable-sdl \
  --disable-png --disable-jpeg --disable-tiff --disable-gif --disable-wic \
  CFLAGS='-O2 -static-libgcc'
make -j2
x86_64-w64-mingw32-gcc -shared -O2 -s -static -static-libgcc \
  -I"$work/libwebp-1.6.0/src" "$source_dir/webp-wrapper.c" \
  "$work/libwebp-1.6.0/src/.libs/libwebp.a" -o "$source_dir/foldericon-webp.dll"
printf '\nBuilt: %s/foldericon-webp.dll\n' "$source_dir"
