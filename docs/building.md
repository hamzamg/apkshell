# Building the modern edition

This page covers the .NET 10 edition. To build the 4.x edition (.NET Framework 4.8, 7z package), follow
[legacy/building.md](legacy/building.md).

## Requirements

| Tool | Why |
|------|-----|
| .NET 10 SDK | `global.json` pins `10.0.404` with `rollForward: latestMajor`. |
| Visual Studio 2022 or later, or Build Tools, with *Desktop development with C++* | NativeAOT links with the MSVC linker. |
| Windows SDK 10.0.26100 | The app targets `net10.0-windows10.0.26100.0`. |
| Windows 11 x64 | The net10 projects build for `win-x64`, or for `win-arm64` with `-p:Platform=ARM64`. |
| MSVC ARM64 build tools (ARM64 only) | NativeAOT links ARM64 code with them. In Visual Studio Installer, add `Microsoft.VisualStudio.Component.VC.Tools.ARM64`. |
| Python 3 | Only for the test sample generator and `eng/icons/make_icons.py`. |

Clone with submodules (`git clone --recursive`), because `ApkShell/PNGDecrush` is a submodule.

### Linker not found

The NativeAOT compiler finds MSVC through `vswhere.exe`. That tool is often not on `PATH`.
If `dotnet publish` cannot find the linker, add its folder:

```powershell
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
```

The scripts in `eng/` and `tests/` already do this.

## Build everything

```powershell
dotnet build ApkShell.sln -c Release -p:Platform=x64
```

This is a JIT build. It checks that everything compiles. The AOT and trimming warnings listed in
`eng/Modern.props` are errors.
The app picks up the shell DLL only if `ApkShell.Native\out\ApkShell.Native.dll` exists, so publish
the DLL first when you need a complete app folder.

## Build the MSIX package

```powershell
.\eng\build-package.ps1
```

The script:

1. Publishes `ApkShell.Native` with NativeAOT into `ApkShell.Native\out`.
2. Builds `ApkShell.App` with `GenerateAppxPackageOnBuild=true`. The app copies the DLL into the package.
3. Writes an unsigned `.msix` into `artifacts\msix` and lists it.

Use `-OutDir <folder>` to write the package elsewhere.

### ARM64

```powershell
.\eng\build-package.ps1 -Platform ARM64
```

This writes `ApkShell.App_<version>_arm64.msix`. The shell DLL, the app and libwebp in it are all ARM64.
The ARM64 libwebp is `ApkShell\LibWebP\libwebp_arm64.dll`. The build copies it as `libwebp_x64.dll`,
the 64-bit name the P/Invokes use. An x64 PC can build this package but cannot run it, so test it on
an ARM64 device. The CLI builds the same way: `dotnet publish ApkShell.Cli -c Release -p:Platform=ARM64`.

The package version comes from `Package.appxmanifest`. A test keeps it equal to `version.txt`.
The package is self-contained (Windows App SDK and .NET runtime inside). Signing is off
(`AppxPackageSigningEnabled=false`); a release signing certificate is not set up yet.

To install the result for testing, see [installing.md](installing.md).

## Build the shell DLL alone

```powershell
dotnet publish ApkShell.Native -c Release -o ApkShell.Native\out
```

The output is one native DLL with no .NET runtime dependency. `libwebp_x64.dll` must sit next to it for WebP
icons.

## Build the CLI

```powershell
dotnet publish ApkShell.Cli -c Release -o ApkShell.Cli\out
```

The output is `apkshellext.exe`, built with NativeAOT. See [cli.md](cli.md).

## Regenerate the app icons

```powershell
python eng/icons/make_icons.py
```

This draws the app icon and writes every MSIX asset size.

## Other scripts in `eng/`

| Script | Purpose |
|--------|---------|
| `build-package.ps1` | Build the MSIX (above). |
| `dev-install.ps1` | Install the built MSIX for testing. See [installing.md](installing.md). |
| `install-release.ps1` | Shipped as `install.ps1` in the release zip. Installs the unsigned package. |
| `build-solution.ps1` | Build the solution for the pre-push hook. |
| `native/*.ps1` | Register the DLL in Windows Sandbox. See [testing.md](testing.md#windows-sandbox). |
| `check-layers.ps1` | 4.x: fail when the parsing layer reaches into the shell layer. |
| `check-layout.ps1` | 4.x: check the publish layout of a Release build. |
| `check-size.ps1` | 4.x: size report of the publish artifacts (advisory). |
| `package-name.ps1` | 4.x: the release archive name from `version.txt`. |
| `release-checks.ps1` | 4.x: check a release tag against the checkout and the built package. |
