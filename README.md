# VL.ImGui.CrossPlatform

Native cimgui for vvvv gamma's VL.ImGui on macOS and Linux.

VL.ImGui ships its native library (`cimgui.dll`) for Windows only. It uses vvvv's fork of Dear ImGui with a
thread-local context, so the macOS and Linux libraries of upstream ImGui.NET don't work with it. This package has
that fork built for:

| Runtime | System |
|---|---|
| `osx-arm64` | macOS 12 or newer on Apple Silicon |
| `linux-x64` | glibc 2.27 or newer (Ubuntu 20.04, Debian 10 and later), no libstdc++ needed |
| `linux-arm64` | glibc 2.27 or newer, no libstdc++ needed |

The libraries are Dear ImGui 1.90.0 (docking branch) with cimgui, built from vvvv/ImGui.NET-nativebuild 95abfbc,
the sources VL.ImGui 2026.8.0-0374 uses.

## Use

Add `VL.ImGui.CrossPlatform` as a dependency of your patch next to VL.ImGui. Exports for macOS and Linux pick the
library up and put it next to the app; nothing else to set up. Windows is not affected.

The package checks two things when a project that references it builds or exports:

- If VL.ImGui itself ships libcimgui for the platform, this package's copy is left out, and the build says that
  VL.ImGui.CrossPlatform is no longer needed. You can then remove it.
- If the ImGui.NET that VL.ImGui ships has another version than the one these libraries were built for, the build
  warns (`VLIMGUICP001`): ImGui will likely crash on macOS and Linux. Use the VL.ImGui.CrossPlatform version that
  matches your vvvv. Set the MSBuild property `VLImGuiCrossPlatformCheck` to `false` to turn the warning off.

## Fonts

VL.ImGui finds the region's fonts by family name through DirectWrite, which exists on Windows only. On macOS and Linux
it falls back to ImGui's built-in 13 px bitmap font, not scaled with the display. Two nodes in the ImGui category fix
that without changing VL.ImGui:

- **FontSwap**: put it after the ImGui region's Layer output (or a Group with it). The region's Fonts pin then works on
  every system: each FontConfig's family is looked up in the system's fonts (Windows names map to their usual
  counterparts, e.g. Segoe UI to Helvetica Neue or DejaVu Sans, Consolas to Menlo or DejaVu Sans Mono) and built at its
  size times the region's DIP factor, so text is sharp on Retina. Without a FontConfig the region gets the system's UI
  font. On Windows it does nothing.
- **FontFile (Cross-Platform)**: a font file that comes with the patch, under a Family Name. FontConfigs of that name
  use it on every system (also on Windows), and its Typeface output is the same font for Skia text.

The font swap acts only where VL.ImGui fell back to its bitmap font, or where a family is registered by FontFile, and
builds the region's font atlas only when its fonts change.

Libraries that render ImGui regions themselves call `ImGuiFontSwap.Check(ILayer)` once per frame instead of the node.
VL.Skia.Renderer.CrossPlatform's renderers do that for their layer, so a patch drawn by them needs no FontSwap node.

## Rebuild

The natives must be built from the same nativebuild commit as the VL.ImGui they run with; a mismatch crashes.

- `native/VERSION` pins the sources. `native/check-version.sh [VL.ImGui version]` fails when they differ from what
  that VL.ImGui was built with (default: `VLVersion` in `Directory.Build.props`).
- `native/build.sh <rid> Release` builds into `artifacts/<rid>/native`. Add `--install` to replace the library in
  `runtimes/<rid>/native` that the package ships. Linux builds for the package need Zig 0.13 (`ZIG=<path to zig>`),
  which targets glibc 2.28 from any Linux host; macOS builds need an Apple Silicon Mac.
- `native/test.sh` checks the libraries in `runtimes/` as they are (exports, glibc, no libstdc++) and loads the one
  matching the machine. It never builds or replaces them.
- `dotnet pack src/VL.ImGui.CrossPlatform.csproj -c Release -o artifacts` makes the package.

## License

MIT (see LICENSE). The bundled libraries are under their own licenses, see THIRD-PARTY-NOTICES.md.
