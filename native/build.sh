#!/usr/bin/env bash
# Builds vvvv's cimgui fork (thread-static ImGui context) for one runtime identifier into artifacts/<rid>/native.
# Builds for the host architecture, or with Zig for any Linux RID.
#
# Usage: native/build.sh <linux-x64|linux-arm64|osx-arm64> [Release|Debug] [--install]
# --install: also replace the committed runtimes/<rid>/native library (the one the package ships). Only Zig builds may
# be installed for Linux RIDs: a host build would need the host's glibc and libstdc++.
# Needs git, cmake 3.15+ and a C++11 compiler.
#
# ZIG=<path to zig> (0.13): Linux RIDs are built with Zig against glibc 2.28 (Debian 10, Ubuntu 20.04 and
# anything newer), from any Linux host, arm64 included, with Zig's libc++ linked in (no libstdc++ needed)
# and the build folders mapped out of the binary. This is how the committed Linux libraries are built.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
root="$(dirname "$here")"
install=0
args=()
for arg in "$@"; do
    case "$arg" in
        --install) install=1 ;;
        *) args+=("$arg") ;;
    esac
done
rid="${args[0]:?usage: native/build.sh <linux-x64|linux-arm64|osx-arm64> [Release|Debug] [--install]}"
config="${args[1]:-Release}"
if [[ "$install" == 1 && "$rid" == linux-* && -z "${ZIG:-}" ]]; then
    echo "--install for $rid needs ZIG: the committed Linux libraries are Zig builds against glibc 2.28" >&2
    exit 1
fi

# shellcheck source=VERSION
source "$here/VERSION"

case "$rid" in
    linux-x64)   expected_arch=x86_64;  built=cimgui.so;    lib=libcimgui.so;    cmake_args=() ;;
    linux-arm64) expected_arch=aarch64; built=cimgui.so;    lib=libcimgui.so;    cmake_args=() ;;
    osx-arm64)   expected_arch=arm64;   built=cimgui.dylib; lib=libcimgui.dylib; cmake_args=(-DCMAKE_OSX_ARCHITECTURES=arm64 -DCMAKE_OSX_DEPLOYMENT_TARGET=12.0) ;;
    *) echo "Unsupported runtime identifier: $rid" >&2; exit 1 ;;
esac

zig="${ZIG:-}"
if [[ -n "$zig" && "$rid" == linux-* ]]; then
    zig_target="$expected_arch-linux-gnu.2.28"
else
    zig=""
    arch="$(uname -m)"
    if [ "$arch" != "$expected_arch" ]; then
        echo "$rid must be built on a $expected_arch host, this is $arch (or set ZIG for Linux RIDs)" >&2
        exit 1
    fi
fi

# Fetch the pinned nativebuild commit with its cimgui and imgui submodules
src="$here/.src/$NATIVEBUILD_COMMIT"
if [ ! -f "$src/cimgui/imgui/imgui.h" ]; then
    rm -rf "$src"
    git init -q "$src"
    git -C "$src" remote add origin "$NATIVEBUILD_REPO"
    git -C "$src" fetch -q --depth 1 origin "$NATIVEBUILD_COMMIT"
    git -C "$src" checkout -q FETCH_HEAD
    git -C "$src" submodule update -q --init --recursive --depth 1
fi

source_version="$(sed -n 's/^#define IMGUI_VERSION *"\(.*\)"/\1/p' "$src/cimgui/imgui/imgui.h")"
if [ "$source_version" != "$IMGUI_VERSION" ]; then
    echo "imgui.h reports $source_version, native/VERSION expects $IMGUI_VERSION" >&2
    exit 1
fi
if ! grep -q "thread_local ImGuiContext\* MyImGuiTLS" "$src/cimgui/imgui/imconfig.h"; then
    echo "imconfig.h has no thread-static ImGui context, this is not vvvv's fork" >&2
    exit 1
fi

build="$here/.build/$rid-$config${zig:+-zig}"
if [ -n "$zig" ]; then
    # Compiler wrappers: cmake takes one program per compiler. No debug info, symbols stripped at link, and the
    # sources, the build folder and Zig mapped to neutral names, so the binary carries no machine's folders. Zig
    # compiles its own libc++ with its own flags: keep Zig in a folder without a user name (/opt/zig, /tmp/zig).
    mkdir -p "$build"
    for tool in cc c++; do
        printf '#!/bin/sh\nexec "%s" %s -target %s -g0 -s -ffile-prefix-map="%s"=src -ffile-prefix-map="%s"=build -ffile-prefix-map="%s"=zig "$@"\n' \
            "$zig" "$tool" "$zig_target" "$src" "$build" "$(dirname "$zig")" > "$build/zig-$tool"
        chmod +x "$build/zig-$tool"
    done
    cmake_args+=(-DCMAKE_SYSTEM_NAME=Linux -DCMAKE_SYSTEM_PROCESSOR="$expected_arch"
        -DCMAKE_C_COMPILER="$build/zig-cc" -DCMAKE_CXX_COMPILER="$build/zig-c++")
fi
if [[ "$rid" == osx-* ]]; then
    # No debug info, and the source and build folders mapped to neutral names, so the binary carries no machine's
    # folders (a home folder holds the user name)
    neutral="-g0 -ffile-prefix-map=$src=src -ffile-prefix-map=$build=build"
    cmake_args+=(-DCMAKE_C_FLAGS="$neutral" -DCMAKE_CXX_FLAGS="$neutral")
fi
cmake -S "$src/cimgui" -B "$build" -DCMAKE_BUILD_TYPE="$config" "${cmake_args[@]}"
cmake --build "$build" --config "$config" --parallel

out="$root/artifacts/$rid/native"
mkdir -p "$out"
cp "$build/$built" "$out/$lib"
if [[ "$rid" == osx-* ]]; then
    # Local symbols and debug notes out; stripping invalidates the signature, so sign again (ad hoc, as before)
    strip -x -S "$out/$lib"
    codesign --force --sign - "$out/$lib"
fi

# No build machine's folders in the binary
for folder in "$root" "$HOME" "/Users/" "/home/"; do
    if LC_ALL=C grep -a -q -F "$folder" "$out/$lib"; then
        echo "$lib contains the folder $folder: build paths were not mapped out" >&2
        exit 1
    fi
done

# Check the exports: C API, docking branch and the thread-static context
if [[ "$rid" == osx-* ]]; then
    symbols="$(nm -gU "$out/$lib")"
else
    symbols="$(nm -D --defined-only "$out/$lib")"
    if [ -n "$zig" ]; then
        glibc="$(objdump -T "$out/$lib" | grep -o 'GLIBC_[0-9.]*' | sort -uV | tail -1)"
        if [ "$(printf '%s\nGLIBC_2.28\n' "$glibc" | sort -V | tail -1)" != "GLIBC_2.28" ]; then
            echo "$lib needs $glibc, more than the glibc 2.28 target" >&2
            exit 1
        fi
    fi
fi
for symbol in igCreateContext igDockSpace MyImGuiTLS; do
    if ! grep -q "$symbol" <<< "$symbols"; then
        echo "$lib does not export $symbol" >&2
        exit 1
    fi
done

echo "Built $out/$lib (ImGui $IMGUI_VERSION, nativebuild ${NATIVEBUILD_COMMIT:0:7}, $config)"
if [[ "$rid" == linux-* ]]; then
    echo "Requires $(objdump -T "$out/$lib" | grep -o 'GLIBC_[0-9.]*' | sort -uV | tail -1)" \
         "and $(objdump -T "$out/$lib" | grep -o 'GLIBCXX_[0-9.]*' | sort -uV | tail -1)"
else
    otool -l "$out/$lib" | grep -A3 LC_BUILD_VERSION | grep -E "minos|sdk" | tr -s ' ' | paste -sd ' ' -
fi
if [ "$install" = 1 ]; then
    mkdir -p "$root/runtimes/$rid/native"
    cp "$out/$lib" "$root/runtimes/$rid/native/$lib"
    echo "Installed into runtimes/$rid/native/$lib"
else
    echo "Not installed: the committed runtimes/$rid/native/$lib is unchanged (pass --install to replace it)"
fi
