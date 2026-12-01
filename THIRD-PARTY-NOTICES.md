# Third-party notices

VL.ImGui.CrossPlatform itself is under the MIT license (see LICENSE). It includes the following third-party software.

## libcimgui (runtimes/<rid>/native: libcimgui.dylib for macOS, libcimgui.so for Linux)

Built with `native/build.sh <rid> Release --install` from the sources pinned in `native/VERSION`: vvvv's fork of cimgui
(https://github.com/vvvv/cimgui, commit ff590b2) with vvvv's fork of Dear ImGui 1.90.0, docking branch
(https://github.com/vvvv/imgui, commit 2e580c8), as referenced by https://github.com/vvvv/ImGui.NET-nativebuild at
commit 95abfbc (the build scripts of that repository are not part of the library). The package has the macOS build
(runtimes/osx-arm64/native/libcimgui.dylib, built on an M1 Mac) and the Linux builds (runtimes/linux-x64 and
runtimes/linux-arm64, built with Zig 0.13 against glibc 2.28: `ZIG=<zig> native/build.sh <rid> Release --install`). The Linux builds
link in LLVM's libc++, libc++abi and libunwind and compiler-rt, as Zig ships them: Apache License 2.0 with LLVM
Exceptions, whose exception lets compiled forms be redistributed without these notices; see
https://llvm.org/LICENSE.txt. Dear ImGui compiles in the stb libraries below and embeds the ProggyClean font as its default font.
FreeType is not part of the build.

### Dear ImGui

The MIT License (MIT)

Copyright (c) 2014-2023 Omar Cornut

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

### cimgui

The MIT License (MIT)

Copyright (c) 2015 Stephan Dilly

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

### stb_truetype, stb_rect_pack, stb_textedit (imstb_*.h in Dear ImGui)

Dual-licensed public domain or MIT; used here under the MIT alternative.

MIT License

Copyright (c) 2017 Sean Barrett

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
of the Software, and to permit persons to whom the Software is furnished to do
so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

### ProggyClean.ttf (embedded in imgui_draw.cpp as the default font)

By Tristan Grimmer (http://www.proggyfonts.net/), under the MIT license as listed in Dear ImGui's docs/FONTS.md.

The MIT License (MIT)

Copyright (c) 2004, 2005 Tristan Grimmer

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
of the Software, and to permit persons to whom the Software is furnished to do
so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

## Inter (in VL.ImGui.CrossPlatform.dll, and help/Fonts: Inter-Regular.ttf)

Inter 4.1, the static Inter-Regular.ttf from the release's extras/ttf (https://github.com/rsms/inter/releases/tag/v4.1).
Copyright (c) 2016 The Inter Project Authors (https://github.com/rsms/inter). Licensed under the SIL Open Font License,
Version 1.1; the full license is next to the font in help/Fonts/OFL.txt and at https://openfontlicense.org. It is an
embedded in VL.ImGui.CrossPlatform.dll as the stand-in for Segoe UI, VL.ImGui's default font, on macOS and Linux
where the system has no Inter, and it is the help patch's example font.
