# ApkShellext2 modern edition (.NET 10, Windows 11)

This edition rebuilds ApkShellext2 on .NET 10. It keeps the parsers and the behaviour of the 4.x line and adds a desktop app and a command line tool. It runs on Windows 11 x64 only (build 22000 or later).

## Components

| Component | Folder | What it is |
|-----------|--------|------------|
| Shell DLL | `ApkShellext2.Native` | NativeAOT COM server loaded by Explorer: icons, thumbnails, info tips, preview pane, classic context menu and the Windows 11 top-level menu. It never uses the network. |
| App | `ApkShellext2.App` | WinUI 3 app packaged as MSIX: package inspector, ADB devices, LAN sharing with a QR code, settings, diagnostics. English, Arabic and French. |
| CLI | `ApkShellext2.Cli` | `apkshellext.exe`: `info`, `icon`, `csv`, `xml`, `rename`, `adb`, `share`, `repair`. Run `apkshellext --help`. |
| Core | `ApkShellext2.Core` | Code shared by the three: settings, menu model, preview rendering, per-user handler registration. |

The parsers in `ApkShellext2/` are shared with the .NET Framework 4.8 build and are compiled into every component.

## What Windows registers

The MSIX package declares the thumbnail handler, the preview handler and the Windows 11 top-level menu. Windows adds them on install and removes them on uninstall.

A package cannot declare an icon handler or an info tip handler. The app therefore has an option in Settings, **Icons and tooltips in every Explorer view**, that registers these two for the current user only (HKCU). Without it, Explorer shows the real app icon from the Medium icons view upwards and a generic icon in Details and List views. Turn the option off before you uninstall the app; otherwise the keys stay and point to a removed DLL, which Explorer ignores.

Settings live in `HKCU\Software\ApkShellext2` and are shared by the app, the DLL and the CLI. The package keeps that key, and the keys of the per-user option, out of registry virtualization so that Explorer sees the same values.

## Build

Requirements: the .NET 10 SDK (see `global.json`), Visual Studio 2022 or later with the *Desktop development with C++* workload (NativeAOT links with MSVC), and the Windows SDK 10.0.26100. If `dotnet publish` cannot find the linker, add `C:\Program Files (x86)\Microsoft Visual Studio\Installer` (the folder of `vswhere.exe`) to `PATH`.

```powershell
.\eng\build-package.ps1
```

This publishes the NativeAOT DLL, then builds an unsigned MSIX into `artifacts\msix`. The package version comes from `Package.appxmanifest`, which a test keeps equal to `version.txt`.

Other builds:

```powershell
dotnet publish ApkShellext2.Cli -c Release -o ApkShellext2.Cli\out
```

## Tests

| What | Command |
|------|---------|
| Parsers and shared code on .NET 10 (also runs the inherited tests) | `dotnet test tests\ApkShellext2.Core.Tests` |
| Command line tool | `dotnet test tests\ApkShellext2.Cli.Tests` |
| Inherited .NET Framework 4.8 suite | `dotnet test tests\ApkShellext2.Tests -p:SignAssembly=false` |
| JIT and NativeAOT give the same output | `tests\ApkShellext2.Core.AotSmoke\run-parity.ps1` |
| Mutation fuzzing of the readers (NativeAOT build) | `tests\ApkShellext2.Fuzz\run-fuzz.ps1` |
| Load the shell DLL the way Explorer does, without registering it | `tests\ApkShellext2.Native.Harness` |

`ApkShellext2.Tests` and `ApkShellext2.Fuzz` are not in `ApkShellext2.sln`; run them by path.

## Install for testing

Turn on Developer Mode in Windows Settings, then:

```powershell
.\eng\dev-install.ps1
```

This installs the app only, without its Explorer handlers, and needs no certificate. Add `-WithShellHandlers` to include them. Remove it with:

```powershell
.\eng\dev-install.ps1 -Uninstall
```

A signed release needs a code signing certificate; that step is not set up yet.

To test the shell DLL without installing anything, use the harness in `tests\ApkShellext2.Native.Harness`, or Windows Sandbox: `eng\native\new-sandbox.ps1` prepares a `.wsb` file, and inside the Sandbox `eng\native\register.ps1` registers the DLL machine-wide (it refuses to run outside Windows Sandbox).

## Known limitations

- Not tested yet: the per-user icons and tooltips option on a normal (non-Sandbox) Windows, release signing, ADB with a real device, and drag and drop into the app.
- Windows Sandbox runs elevated with UAC off, so COM ignores HKCU classes there; per-user registration cannot be checked in Sandbox.
- No CI job builds or tests the .NET 10 projects yet; the workflows cover the 4.x edition only.

## Troubleshooting

`apkshellext repair` shows which handlers are registered. `apkshellext repair --clear-caches` restarts Explorer and deletes its icon and thumbnail caches after asking. The app's Diagnostics page shows the same registration state and the end of the log.

## Third-party components

| Component | Version | License | Used by |
|-----------|---------|---------|---------|
| Windows App SDK (WinUI, Foundation) | 2.7.2 | Microsoft Software License Terms; files the package places with the app may be redistributed | App |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | App |
| System.CommandLine | 3.0.1 | MIT | CLI |
| QRCoder | 1.10.0 | MIT | CLI, App |
| System.Drawing.Common | 10.0.16 | MIT | Shell DLL, CLI, App |
| libwebp | 1.6.0, bundled in `ApkShellext2/LibWebP` | BSD-3-Clause | all |

The components inherited from the 4.x line keep the licenses listed in the [main README](../README.md#thanks).

## Changes from 4.2.0

- Shell DLL rebuilt with NativeAOT: no .NET Framework, no regasm, faster first load.
- Windows 11 top-level context menu.
- New WinUI 3 app and `apkshellext` command line tool, including ADB install and uninstall and LAN sharing with a QR code.
- MSIX packaging; Windows 11 only.
- No update check inside Explorer. The DLL never uses the network.
- Icon cache keys include the drawing settings, so a new adaptive icon shape shows at once.
- Parsers fuzzed in their NativeAOT build.
