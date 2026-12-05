# Third-party notices for the portable candidate

These notices cover redistributed dependencies, not the EyeCare4U project. **The owner has not selected an EyeCare4U license. That decision blocks a public release.** No project license is granted or inferred here.

| Redistributed component | Version | Upstream license / included notice |
| --- | --- | --- |
| Microsoft.Data.Sqlite and Microsoft.Data.Sqlite.Core | 11.0.0 | MIT; .NET Foundation and Contributors; `licenses/Microsoft.Data.Sqlite-LICENSE.txt` |
| SQLitePCLRaw bundle/config/core/provider | 3.0.5 | Apache-2.0; SourceGear, LLC (package copyright 2014–2025); `licenses/SQLitePCLRaw-LICENSE.txt` and upstream `SQLitePCLRaw-NOTICE.txt` |
| SQLite native library | 3.53.4 | Package license declares public domain; `licenses/SQLite-LICENSE.txt` and the SQLite notice above |
| .NET runtime and Windows Desktop (WPF/Windows Forms) | 10.0.15 | MIT plus upstream third-party notices; runtime-pack licenses/notices and WPF/Windows Forms notice files in `licenses/` |

Microsoft.Data.Sqlite source/license: https://github.com/dotnet/efcore/tree/v11.0.0
SQLitePCLRaw source/license/NOTICE: https://github.com/ericsink/SQLitePCL.raw/tree/ed046114d5a30534e13294d94d78eb73de896ad4
SQLite copyright statement: https://sqlite.org/copyright.html
.NET runtime: https://github.com/dotnet/runtime/tree/v10.0.15
WPF notices: https://github.com/dotnet/wpf/blob/v10.0.15/THIRD-PARTY-NOTICES.TXT
Windows Forms notices: https://github.com/dotnet/winforms/blob/v10.0.15/THIRD-PARTY-NOTICES.TXT

Upstream license/notice files are included without editing. Runtime-pack license/notices are copied from the exact restored packs during packaging. The app icon is the repository's original asset. Windows system sound aliases are referenced; no external audio files are redistributed.

Build/test tools are not shipped: .NET SDK 10.0.404 (MIT plus its upstream notices), Microsoft.NET.Test.Sdk 17.14.1 (MIT), xunit 2.9.3 (Apache-2.0), xunit.runner.visualstudio 3.1.4 (Apache-2.0) and their test-only transitives. The test-only xunit v2 package is legacy/security-fixes-only per official NuGet metadata; it is retained because the existing suite works and no vulnerability was reported, without a feature-only migration to v3. Exact runtime and test dependency versions/hashes are in committed packages.lock.json files.

The package script preserves required upstream notices; this inventory is not a substitute for the owner's public-release license review.

## Milestone 7A camera components

| Component | Pinned version/source | Redistributed terms / notice |
| --- | --- | --- |
| FlashCap + FlashCap.Core | 1.13.0; kekyo/FlashCap f14ed6303ed621efe198ddbebbb3b9521bb713a1 | Apache-2.0; licenses/FlashCap-LICENSE |
| OpenCvSharp5 + OpenCvSharp5.runtime.win.slim | 5.1.0.20261125; shimat/opencvsharp 579d40f72cd52c8f8cf5eaf0c6957eb69c7e892a | Apache-2.0; licenses/OpenCvSharp-LICENSE |
| OpenCV native | 5.1.0; wrapper submodule e4f78fbcf1a773fbed69e14500e8b734963eb585 | Apache-2.0 and native third-party terms; licenses/OpenCV-* |
| Frontal Haar cascade | opencv/opencv 08da8bc27a49ee819ff0c1e26981e36b449eefa6 | Embedded Intel Open Source Computer Vision Library license; original XML plus licenses/OpenCV-cascade-LICENSE.txt |
| Intel IPP/IWI | 2026.1.0; opencv/opencv_3rdparty 4fe81acdb1688d5f2a3fa6f34b1c28793e706f0b, ippicv_2026.1.0_win_intel64_20260922_general.zip | Intel Simplified Software License (October 2022), permits unmodified binary redistribution with copyright/terms; licenses/Intel-ippicv_win-EULA.rtf and Intel-ippicv_win-third-party-programs.txt. These components are not covered by Apache-2.0. |

This software is based in part on the work of the Independent JPEG Group.

The exact native DLL reports zlib 1.3.1 (zlib), libjpeg-turbo 3.1.3 (IJG/BSD), WebP 1.6.0 (BSD), PNG 1.6.55 (libpng), TIFF 4.7.1 (TIFF/BSD), OpenJPEG 2.5.4 (BSD), ITT 3.25.4 (BSD option), Protobuf 3.19.1 (BSD), Flatbuffers 25.9.23 (Apache), HarfBuzz (Old MIT), CLAPACK (BSD), SoftFloat (BSD), and OpenCL headers (permissive). Unmodified upstream copyright/license files from the pinned OpenCV submodule are included individually in licenses/OpenCV-*; libjpeg-turbo's original README.ijg is included alongside its license. ITT's upstream dual license permits the included BSD alternative. Native build information describes a broader underlying OpenCV build than the slim managed wrapper surface. It reports FFmpeg support, but this package ships no FFmpeg plugin/DLL, and no OpenCV video capture is used. FlashCap supplies DirectShow capture; CPU Mat processing uses no GPU/UMat path. No runtime model/network download is implemented.

Upstream source roots: https://github.com/kekyo/FlashCap/tree/f14ed6303ed621efe198ddbebbb3b9521bb713a1 ; https://github.com/shimat/opencvsharp/tree/579d40f72cd52c8f8cf5eaf0c6957eb69c7e892a ; https://github.com/opencv/opencv/tree/e4f78fbcf1a773fbed69e14500e8b734963eb585 . Intel archive checksum was checked against OpenCV's pinned ippicv.cmake (MD5 d24183f73b413c5b4e2d2b371affc82a); archive is not shipped. Exact package integrity hashes are in lock files; model SHA-256 is in Models/model-manifest.json and checked before initialization and in ZIP validation. Notices do not choose an EyeCare4U project license. Public release still needs the owner's license decision and review.
