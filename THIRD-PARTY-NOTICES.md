# Third-party notices

ApkShell is MIT licensed (see [LICENSE](LICENSE)). It uses the components below.
Each component keeps its own license.

## Shipped components

| Component | Version | License | Used by | Link |
|-----------|---------|---------|---------|------|
| libwebp | 1.6.0, built from source, in `ApkShell/LibWebP` | BSD-3-Clause | 4.x DLL, shell DLL, CLI, app | [chromium.googlesource.com/webm/libwebp](https://chromium.googlesource.com/webm/libwebp) |
| WebP-wrapper | upstream `79e4234`, vendored in `ApkShell/WebP-wrapper` | MIT | all editions | [JosePineiro/WebP-wrapper](https://github.com/JosePineiro/WebP-wrapper) |
| SVG (SVG.NET) | 3.5.0 sources, trimmed, vendored in `ApkShell/SVG` | Ms-PL | all editions (vector drawables) | [vvvv/SVG](https://github.com/vvvv/SVG) |
| PlistCS | upstream `0fc69e7` with local hardening, vendored in `ApkShell/PlistCS` | MIT | all editions (iOS plist) | [animetrics/PlistCS](https://github.com/animetrics/PlistCS) |
| PNGDecrush | git submodule `ApkShell/PNGDecrush` | MIT | all editions (iOS PNG) | [MikeWeller/PNGDecrush](https://github.com/MikeWeller/PNGDecrush) |
| Ultimate Social icon set | — | see the upstream page | overlay icons | [iconfinder.com/iconsets/ultimate-social](https://www.iconfinder.com/iconsets/ultimate-social) |
| Windows App SDK (WinUI, Foundation) | 2.7.2 | Microsoft Software License Terms; the files the package places with the app may be redistributed | app | [microsoft/WindowsAppSDK](https://github.com/microsoft/WindowsAppSDK) |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | app | [CommunityToolkit/dotnet](https://github.com/CommunityToolkit/dotnet) |
| System.CommandLine | 3.0.1 | MIT | CLI | [dotnet/command-line-api](https://github.com/dotnet/command-line-api) |
| Readex Pro font | 1.205, variable font in `ApkShell.App/Assets/Fonts` | SIL OFL 1.1 ([text](ApkShell.App/Assets/Fonts/ReadexPro-OFL.txt), also in the package) | app | [googlefonts/readexpro](https://github.com/googlefonts/readexpro) |
| QRCoder | 1.10.0 | MIT | CLI, app | [codebude/QRCoder](https://github.com/codebude/QRCoder) |
| System.Drawing.Common | 10.0.16 | MIT | shell DLL, CLI, app | [dotnet/winforms](https://github.com/dotnet/winforms) |

## References (no code included)

| Work | What it gave | Link |
|------|--------------|------|
| apk-info | Split-APK container layout and anti-zip-bomb approach | [delvinru/apk-info](https://github.com/delvinru/apk-info) |
| apkspec | Unofficial split-APK bundle specification | [apkspec.readthedocs.io](https://apkspec.readthedocs.io/) |

## Test-only components

These are used by the test projects and are not shipped.

| Component | Version | License |
|-----------|---------|---------|
| NUnit | 5.0.0 (net10 tests); 3.14.0 (net48 tests) | MIT |
| NUnit3TestAdapter | 6.4.0; 4.6.0 | MIT |
| NUnit.Analyzers | 4.16.0 | MIT |
| Microsoft.NET.Test.Sdk | 18.13.0; 17.12.0 | MIT |

Versions of the .NET 10 packages come from [Directory.Packages.props](Directory.Packages.props).
