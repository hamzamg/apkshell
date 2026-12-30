# Third-party notices

ApkShell is MIT licensed (see [LICENSE](LICENSE)). It uses the components below.
Each component keeps its own license.

## Shipped components

| Component | Version | License | Used by | Link |
|-----------|---------|---------|---------|------|
| libwebp | 1.6.0, built from source, in `third_party/libwebp` | BSD-3-Clause | shell DLL, CLI, app | [chromium.googlesource.com/webm/libwebp](https://chromium.googlesource.com/webm/libwebp) |
| SVG (SVG.NET) | 3.5.0 sources, trimmed, vendored in `third_party/SVG` | Ms-PL | shell DLL, CLI, app (vector drawables) | [vvvv/SVG](https://github.com/vvvv/SVG) |
| Windows App SDK (WinUI, Foundation) | 2.7.2 | Microsoft Software License Terms; the files the package places with the app may be redistributed | app | [microsoft/WindowsAppSDK](https://github.com/microsoft/WindowsAppSDK) |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | app | [CommunityToolkit/dotnet](https://github.com/CommunityToolkit/dotnet) |
| System.CommandLine | 3.0.1 | MIT | CLI | [dotnet/command-line-api](https://github.com/dotnet/command-line-api) |
| Readex Pro font | 1.205, variable font in `src/ApkShell.App/Assets/Fonts` | SIL OFL 1.1 ([text](src/ApkShell.App/Assets/Fonts/ReadexPro-OFL.txt), also in the package) | app | [googlefonts/readexpro](https://github.com/googlefonts/readexpro) |
| Simple Icons | Apple, App Store, Google Play and GitHub marks | CC0 1.0 | shell DLL, app | [simple-icons/simple-icons](https://github.com/simple-icons/simple-icons) |
| Android robot | badge of `.apk` files | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | shell DLL, CLI, app | [Brand guidelines](https://developer.android.com/distribute/marketing-tools/brand-guidelines) |
| Material Symbols | QR code symbol | Apache-2.0 | app | [google/material-design-icons](https://github.com/google/material-design-icons) |
| QRCoder | 1.10.0 | MIT | CLI, app | [codebude/QRCoder](https://github.com/codebude/QRCoder) |
| System.Drawing.Common | 10.0.16 | MIT | shell DLL, CLI, app | [dotnet/winforms](https://github.com/dotnet/winforms) |

The Android robot is reproduced or modified from work created and shared by Google and used according to terms
described in the Creative Commons 3.0 Attribution License.

The Android, Apple, App Store, Google Play, Amazon, Aptoide, APKMirror, Microsoft, Windows and GitHub marks belong to their owners. ApkShell
shows them only to name a platform, a store or a site, and is not affiliated with their owners.

## References (no code included)

| Work | What it gave | Link |
|------|--------------|------|
| apk-info | Split-APK container layout and anti-zip-bomb approach | [delvinru/apk-info](https://github.com/delvinru/apk-info) |
| apkspec | Unofficial split-APK bundle specification | [apkspec.readthedocs.io](https://apkspec.readthedocs.io/) |

## Test-only components

These are used by the test projects and are not shipped.

| Component | Version | License |
|-----------|---------|---------|
| NUnit | 5.0.0 | MIT |
| NUnit3TestAdapter | 6.4.0 | MIT |
| NUnit.Analyzers | 4.16.0 | MIT |
| Microsoft.NET.Test.Sdk | 18.13.0 | MIT |

Versions of the .NET 10 packages come from [Directory.Packages.props](Directory.Packages.props).
