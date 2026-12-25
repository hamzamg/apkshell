# ApkShell

**English** | [العربية](README.ar.md)

[![release](https://img.shields.io/badge/release-5.4.0-blue)](https://github.com/hamzamg/apkshell/releases/latest)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](docs/README.md)
[![.NET Framework](https://img.shields.io/badge/.NET_Framework-4.8-512BD4)](docs/legacy/building.md)
[![license](https://img.shields.io/badge/license-MIT-green)](LICENSE)
[![website](https://img.shields.io/badge/website-hamzamg.github.io-2f7fe0)](https://hamzamg.github.io/apkshell/)

ApkShell is a Windows shell extension for mobile and Windows app packages.
File Explorer shows the real app icon, a tooltip with the package facts, a preview and a context menu.
It reads Android (`.apk`, `.aab`, split bundles), iOS (`.ipa`), Windows (`.appx`, `.appxbundle`) and HarmonyOS (`.hap`) packages.
The DLL that runs inside Explorer never uses the network.
The modern edition adds a desktop app and a command line tool.

Website: <https://hamzamg.github.io/apkshell/> (replaces the old apkshellext.com site).

## Editions

| Edition | Runs on | Ships as | Status |
|---------|---------|----------|--------|
| **4.x (legacy)** | Windows 10 and 11, .NET Framework 4.8 | 7z archive with `install.bat` | Legacy, [releases on nkh0472/apkshellext](https://github.com/nkh0472/apkshellext/releases) |
| **5.x (modern)** | Windows 11 x64 or ARM64 (build 22000+), .NET 10 | MSIX: NativeAOT shell DLL, WinUI 3 app, `apkshellext` CLI | [Current release (5.4.0)](https://github.com/hamzamg/apkshell/releases/latest) |

Both editions share the package parsers in `ApkShell/`.

## Supported file types

| Extension | Icon | Info tip | Thumbnail | Preview pane (5.0) | Context menu |
|-----------|:----:|:--------:|:---------:|:------------------:|:------------:|
| `.apk` | ✔ | ✔ | ✔ | ✔ | ✔ |
| `.apks` `.apkm` `.xapk` (split bundles) | ✔ | ✔ | — | ✔ | ✔ |
| `.aab` | ✔ | — | — | ✔ | 5.0 only |
| `.ipa` | ✔ | ✔ | ✔ | ✔ | ✔ |
| `.appx` `.appxbundle` | ✔ | ✔ | ✔ | ✔ | ✔ |
| `.hap` (HarmonyOS, 5.x only) | ✔ | ✔ | ✔ | ✔ | ✔ |

`.xap` is not supported.
In 5.0, the per-file icon and the info tip need an option in the app; see [Install](#install).

## Features

| Area | What it does |
|------|--------------|
| **Icons** | Real app icon at every Explorer size. Android adaptive icons use Android's 1.5x center crop. 5.0 can also mask them (circle, rounded square, squircle). |
| **Thumbnails** | Preview of `.apk` files in the folder view. 5.0 also draws `.ipa`, `.appx` and `.hap`. |
| **Explorer columns (5.x)** | App name, package id, version and publisher as sortable columns. Turn them on in the app settings; Windows asks for administrator approval. |
| **Info tip** | Version, package, size, min/target SDK and packer. The pattern is configurable. |
| **Preview pane (5.0)** | Icon, name and package facts in Explorer's preview pane. Right-to-left languages are mirrored. |
| **Context menu** | Rename from a pattern, copy information, store pages (Google Play, Amazon, APKMirror, App Store, Microsoft Store) and a VirusTotal hash lookup. 4.x also exports CSV and extracts XML from the menu. |
| **Windows 11 menu** | 4.x and 5.0 both add a top-level entry to the Windows 11 menu. The classic menu stays under *Show more options*. |
| **Desktop app (5.0)** | Package inspector with permissions (dangerous ones highlighted), side-by-side comparison of two packages, ADB devices with drag-and-drop install and a list of the installed apps with their icons (details, save to the PC, uninstall), LAN sharing with a QR code, settings, diagnostics and updates that install from the app. English, Arabic and French. |
| **CLI (5.0)** | `apkshellext info` (with `--permissions`), `compare`, `icon`, `csv`, `xml`, `rename`, `adb`, `share` and `repair`. See [docs/cli.md](docs/cli.md). |
| **Hardened parsing** | Every read has size and compression-ratio limits. Readers are fuzzed. WebP icons use libwebp 1.6.0. |
| **Languages** | The 4.x shell strings ship in 19 languages. |

## Screenshots

Package icons in File Explorer (APK, APPX, IPA):

![Package icons in File Explorer](docs/images/explorer-icons.png)

| Inspector (English) | Inspector (Arabic) | Devices |
|:--:|:--:|:--:|
| ![App inspector in English](docs/images/app-inspector-en.png) | ![App inspector in Arabic](docs/images/app-inspector-ar.png) | ![ADB devices page](docs/images/app-devices.png) |

| Share | Settings | Diagnostics |
|:--:|:--:|:--:|
| ![LAN sharing with a QR code](docs/images/app-share.png) | ![Settings page](docs/images/app-settings.png) | ![Diagnostics page](docs/images/app-diagnostics.png) |

## Architecture

The modern edition has four projects. They all compile the shared parsers from `ApkShell/`.
Details: [docs/architecture.md](docs/architecture.md).

```mermaid
flowchart LR
    Src["ApkShell/<br/>parsers, imaging, vendored libraries<br/>also the 4.x net48 DLL"]
    Core["ApkShell.Core<br/>net10 library"]
    Native["ApkShell.Native<br/>NativeAOT shell DLL"]
    Cli["ApkShell.Cli<br/>apkshellext.exe"]
    App["ApkShell.App<br/>WinUI 3 app, MSIX"]
    Tests["tests/<br/>NUnit, AOT parity, fuzzing, harness"]
    Src -- "linked sources" --> Core
    Core --> Native
    Core --> Cli
    Core --> App
    Native -- "DLL packaged with" --> App
    Tests -. "test" .-> Core
    Tests -. "test" .-> Cli
    Tests -. "load" .-> Native
```

How Explorer gets an icon from the modern DLL:

```mermaid
flowchart TD
    Reg["Registration<br/>MSIX manifest, or the app's per-user option in HKCU"]
    Clsid["Explorer looks up the handler CLSID for the file extension"]
    Load["COM loads ApkShell.Native.dll<br/>and calls DllGetClassObject"]
    Handler["IconHandler or ThumbnailHandler<br/>no CLR is loaded"]
    Cache{"Icon in cache?"}
    Reader["PackageReaderFactory picks the reader<br/>APK, AAB, split bundle, IPA, APPX"]
    Chain["Icon source chain<br/>manifest reference, archive image, vector drawable"]
    Bitmap["Resize, optional overlay<br/>HICON or HBITMAP to Explorer"]
    Generic["Generic platform icon"]
    Reg --> Clsid --> Load --> Handler --> Cache
    Cache -- "yes" --> Bitmap
    Cache -- "no" --> Reader --> Chain
    Chain -- "bitmap" --> Bitmap
    Chain -- "nothing readable" --> Generic
```

## Install

**5.0 (modern):** download `ApkShell-5.4.0-x64.zip` from the [latest release](https://github.com/hamzamg/apkshell/releases/latest) and extract it.
The package is not signed yet: turn on Developer Mode, then run `.\install.ps1 -WithShellHandlers` in that folder.
To test a local build instead, run `.\eng\build-package.ps1` and `.\eng\dev-install.ps1 -WithShellHandlers`.
In the app, open Settings and turn on **Icons and tooltips in every Explorer view** for icons in every view and the info tip.
Details: [docs/installing.md](docs/installing.md).

**4.x (legacy):** extract the release archive to a permanent folder, such as `C:\Program Files\ApkShell\`.
Run `install.bat` as administrator, or `install_user.bat` without admin rights.
`update.bat` upgrades in place and `uninstall.bat` removes it.
Details: [docs/installing.md](docs/installing.md#4x-edition).

## Build

5.0 needs the .NET 10 SDK, Visual Studio with the *Desktop development with C++* workload and the Windows SDK 10.0.26100.

```powershell
dotnet build ApkShell.sln -c Release -p:Platform=x64
.\eng\build-package.ps1
```

Details: [docs/building.md](docs/building.md). The 4.x build guide is [docs/legacy/building.md](docs/legacy/building.md).

## Documentation

| Document | Content |
|----------|---------|
| [docs/README.md](docs/README.md) | Index of all documentation |
| [docs/architecture.md](docs/architecture.md) | Projects, hosting model, COM handlers, registration |
| [docs/building.md](docs/building.md) | Build the modern edition |
| [docs/installing.md](docs/installing.md) | Install, remove and repair both editions |
| [docs/cli.md](docs/cli.md) | Every `apkshellext` command and option |
| [docs/testing.md](docs/testing.md) | Test projects, fuzzing, harness and Windows Sandbox |
| [Privacy Policy](https://hamzamg.github.io/apkshell/privacy.html), [Terms of Service](https://hamzamg.github.io/apkshell/terms.html) | Also in the app, under **About**. [docs/legal.md](docs/legal.md) says how to change them |
| [docs/decisions/README.md](docs/decisions/README.md) | Architecture decision records |
| [docs/legacy/](docs/legacy/building.md) | Build guide and architecture of the 4.x edition |
| [CHANGELOG.md](CHANGELOG.md) | Release history |
| [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) | Third-party components and licenses |
| [CONTRIBUTING.md](CONTRIBUTING.md) | Language and comment rules |
| [SECURITY.md](SECURITY.md) | How to report a vulnerability |

## Project history

| Period | Maintainer | Contribution |
|--------|-----------|--------------|
| 2009 – | [kkguo](https://github.com/kkguo) | Original author of ApkShell |
| – 2023 | [1595901624](https://github.com/1595901624) | Maintained v3.x, created the `ApkShellext2_hy` branch (.aab support and more) |
| 2026 – | [nkh0472](https://github.com/nkh0472) | Maintainer of 4.x: dependency modernization (libwebp 1.6.0), Windows 11 icon fixes, localized labels, split-APK bundles, archive hardening |
| 2026 – | [hamzamg](https://github.com/hamzamg) | Maintainer of the 5.x modern edition: .NET 10 NativeAOT shell DLL, WinUI 3 app, CLI, MSIX, docs and the [project website](https://hamzamg.github.io/apkshell/) |

## License

[MIT](LICENSE). Copyright (c) 2015 Jingang Guo, KK; Copyright (c) 2023 1595901624; Copyright (c) 2026 nkh0472.
Third-party components keep their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
