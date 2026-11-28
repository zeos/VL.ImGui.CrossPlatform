#!/usr/bin/env bash
# Checks the committed libraries in runtimes/<rid>/native as they are; never builds or replaces them.
# For every RID: the exports (C API, docking branch, vvvv's thread-static context), no build folders in the binary,
# and for Linux the glibc ceiling (2.28) and no libstdc++. On a matching host it also loads the library with
# python3 ctypes, creates an ImGui context and reads the version back.
#
# Usage: native/test.sh [rid ...]   (default: all three)
# Needs binutils (nm, objdump) for Linux RIDs, Xcode tools (nm) for osx-arm64, python3 for the load test.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
root="$(dirname "$here")"
# shellcheck source=VERSION
source "$here/VERSION"

rids=("$@")
[ ${#rids[@]} -eq 0 ] && rids=(linux-x64 linux-arm64 osx-arm64)

case "$(uname -s)-$(uname -m)" in
    Linux-x86_64)  host=linux-x64 ;;
    Linux-aarch64) host=linux-arm64 ;;
    Darwin-arm64)  host=osx-arm64 ;;
    *)             host= ;;
esac

status=0
fail() { echo "FAIL  $1: $2" >&2; status=1; }

for rid in "${rids[@]}"; do
    case "$rid" in
        osx-*) lib="$root/runtimes/$rid/native/libcimgui.dylib" ;;
        *)     lib="$root/runtimes/$rid/native/libcimgui.so" ;;
    esac
    if [ ! -f "$lib" ]; then
        fail "$rid" "no $lib"
        continue
    fi

    if [[ "$rid" == osx-* ]]; then
        if command -v nm >/dev/null && [ "$(uname -s)" = Darwin ]; then
            symbols="$(nm -gU "$lib")"
        else
            symbols=""
            echo "skip  $rid: exports not checked (needs macOS nm)"
        fi
    else
        symbols="$(nm -D --defined-only "$lib")"
        glibc="$(objdump -T "$lib" | grep -o 'GLIBC_[0-9.]*' | sort -uV | tail -1)"
        if [ "$(printf '%s\nGLIBC_2.28\n' "$glibc" | sort -V | tail -1)" != "GLIBC_2.28" ]; then
            fail "$rid" "needs $glibc, more than glibc 2.28"
        fi
        if objdump -p "$lib" | grep -q 'NEEDED.*libstdc++'; then
            fail "$rid" "needs libstdc++"
        fi
    fi
    if [ -n "$symbols" ]; then
        for symbol in igCreateContext igDockSpace MyImGuiTLS; do
            grep -q "$symbol" <<< "$symbols" || fail "$rid" "does not export $symbol"
        done
    fi
    for folder in "/Users/" "/home/"; do
        if LC_ALL=C grep -a -q -F "$folder" "$lib"; then
            fail "$rid" "contains the build folder $folder"
        fi
    done

    if [ "$rid" = "$host" ] && command -v python3 >/dev/null; then
        version="$(python3 - "$lib" <<'EOF'
import ctypes, sys
lib = ctypes.CDLL(sys.argv[1])
lib.igCreateContext.restype = ctypes.c_void_p
lib.igCreateContext.argtypes = [ctypes.c_void_p]
lib.igGetVersion.restype = ctypes.c_char_p
lib.igDestroyContext.argtypes = [ctypes.c_void_p]
context = lib.igCreateContext(None)
if not context:
    sys.exit("igCreateContext returned null")
print(lib.igGetVersion().decode())
lib.igDestroyContext(context)
EOF
)" || { fail "$rid" "load test failed"; continue; }
        if [ "$version" != "$IMGUI_VERSION" ]; then
            fail "$rid" "loads ImGui $version, native/VERSION expects $IMGUI_VERSION"
        else
            echo "ok    $rid: loaded, igCreateContext works, ImGui $version"
        fi
    fi
    echo "done  $rid: $(basename "$lib")"
done
exit $status
