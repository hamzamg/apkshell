# Building

This page covers 6.x. The 4.x edition, no longer supported, is built from the tag [`v5.4.0`](https://github.com/hamzamg/apkshell/blob/v5.4.0/docs/legacy/building.md).

## Requirements

| Tool | Why |
|------|-----|
| .NET 10 SDK | `global.json` pins `10.0.404` with `rollForward: latestFeature`. |
| Visual Studio 2022 or later, or Build Tools, with *Desktop development with C++* | NativeAOT links with the MSVC linker. |
| Windows SDK 10.0.26100 | The app targets `net10.0-windows10.0.26100.0`. |
| Windows 11 x64 | The net10 projects build for `win-x64`, or for `win-arm64` with `-p:Platform=ARM64`. |
| MSVC ARM64 build tools (ARM64 only) | NativeAOT links ARM64 code with them. In Visual Studio Installer, add `Microsoft.VisualStudio.Component.VC.Tools.ARM64`. |
| Python 3 | Only for the test sample generator and `eng/icons/make_icons.py`. |

Clone with submodules (`git clone --recursive`), because `third_party/PNGDecrush` is a submodule.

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
The app picks up the shell DLL only if `src\ApkShell.Native\out\ApkShell.Native.dll` exists, so publish
the DLL first when you need a complete app folder.

## Build the MSIX package

```powershell
.\eng\build-package.ps1
```

The script:

1. Publishes `ApkShell.Native` with NativeAOT into `src\ApkShell.Native\out`.
2. Builds `ApkShell.App` with `GenerateAppxPackageOnBuild=true`. The app copies the DLL into the package.
3. Writes an unsigned `.msix` into `artifacts\msix` and lists it.

Use `-OutDir <folder>` to write the package elsewhere.

### Release files

```powershell
.\eng\build-release.ps1
```

This builds the x64 and ARM64 packages and the command line tool, and writes the zips and the notes into
`artifacts\release`. CI runs it on every pull request. After a merge to `main`, once all checks pass, CI
publishes the files as a new release and records where they were built. Check a download with
`gh attestation verify <file> --repo hamzamg/apkshell`.

### ARM64

```powershell
.\eng\build-package.ps1 -Platform ARM64
```

This writes `ApkShell.App_<version>_arm64.msix`. The shell DLL, the app and libwebp in it are all ARM64.
The ARM64 libwebp is `third_party\libwebp\libwebp_arm64.dll`. The build copies it as `libwebp_x64.dll`,
the 64-bit name the P/Invokes use. An x64 PC can build this package but cannot run it, so test it on
an ARM64 device. The CLI builds the same way: `dotnet publish src\ApkShell.Cli -c Release -p:Platform=ARM64`.

The package version comes from `Package.appxmanifest`. A test keeps it equal to `version.txt`.
The package is self-contained (Windows App SDK and .NET runtime inside). Signing is off
(`AppxPackageSigningEnabled=false`); a release signing certificate is not set up yet.

To install the result for testing, see [installing.md](installing.md).

## Build the shell DLL alone

```powershell
dotnet publish src\ApkShell.Native -c Release -o src\ApkShell.Native\out
```

The output is one native DLL with no .NET runtime dependency. `libwebp_x64.dll` must sit next to it for WebP
icons.

## Build the CLI

```powershell
dotnet publish src\ApkShell.Cli -c Release -o src\ApkShell.Cli\out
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
| `build-release.ps1` | Build the release zips and notes (above). |
| `build-legal-pages.ps1` | Write the privacy and terms pages from the app strings. See [legal.md](legal.md). |
| `build-solution.ps1` | Build the solution for the pre-push hook. |
| `native/*.ps1` | Register the DLL in Windows Sandbox. See [testing.md](testing.md#windows-sandbox). |
| `check-layers.ps1` | Fail when the parsing layer reaches into the shell layer. |
