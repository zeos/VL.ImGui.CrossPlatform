#!/usr/bin/env bash
# Fails when native/VERSION differs from what the referenced VL.ImGui package was built with
# A mismatched cimgui crashes at runtime.
#
# Usage: native/check-version.sh [VL.ImGui version]   (default: VLVersion in Directory.Build.props)
#
# The VL.ImGui nuspec records the VL.StandardLibs commit it was built from. That commit pins the
# ImGui.NET version (Directory.Packages.props) and the nativebuild submodule.
# Needs curl, unzip and git.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
root="$(dirname "$here")"
feed=https://teamcity.vvvv.org/guestAuth/app/nuget/feed/_Root/default/v3/flatcontainer
standardlibs=https://github.com/vvvv/VL.StandardLibs.git

# shellcheck source=VERSION
source "$here/VERSION"

for tool in curl unzip git; do
    if ! command -v "$tool" >/dev/null; then
        echo "check-version.sh needs $tool" >&2
        exit 1
    fi
done

vl_version="${1:-$(sed -n 's:.*<VLVersion>\(.*\)</VLVersion>.*:\1:p' "$root/Directory.Build.props")}"
if [ -z "$vl_version" ]; then
    echo "No VLVersion in Directory.Build.props" >&2
    exit 1
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

version_lower="$(tr '[:upper:]' '[:lower:]' <<< "$vl_version")"
curl -fsSL "$feed/vl.imgui/$version_lower/vl.imgui.$version_lower.nupkg" -o "$work/vl.imgui.nupkg"
commit="$(unzip -p "$work/vl.imgui.nupkg" '*.nuspec' | sed -n 's:.*<repository[^>]*commit="\([0-9a-f]*\)".*:\1:p')"
if [ -z "$commit" ]; then
    echo "The VL.ImGui $vl_version nuspec has no repository commit" >&2
    exit 1
fi

git init -q "$work/standardlibs"
git -C "$work/standardlibs" remote add origin "$standardlibs"
git -C "$work/standardlibs" fetch -q --depth 1 --filter=blob:none origin "$commit"
nativebuild="$(git -C "$work/standardlibs" ls-tree FETCH_HEAD VL.ImGui/dependencies/ImGui.NET-nativebuild | awk '{print $3}')"
imgui_net="$(git -C "$work/standardlibs" show FETCH_HEAD:Directory.Packages.props | sed -n 's:.*Include="ImGui.NET" *Version="\([^"]*\)".*:\1:p')"

status=0
check() {
    if [ "$2" == "$3" ]; then
        printf 'ok        %-20s %s\n' "$1" "$2"
    else
        printf 'MISMATCH  %-20s native/VERSION has %s, VL.ImGui %s uses %s\n' "$1" "$2" "$vl_version" "$3"
        status=1
    fi
}

echo "VL.ImGui $vl_version was built from VL.StandardLibs $commit"
check STANDARDLIBS_COMMIT "$STANDARDLIBS_COMMIT" "$commit"
check NATIVEBUILD_COMMIT "$NATIVEBUILD_COMMIT" "$nativebuild"
check IMGUI_NET_VERSION "$IMGUI_NET_VERSION" "$imgui_net"
exit $status
