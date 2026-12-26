# Architecture decision records

These are the decisions behind 6.x, all taken in December 2026.
Each line is a short English summary. "Owner" marks a decision the project owner made.

| # | Title | Status | Decision |
|---|-------|--------|----------|
| ADR-001 | No network in the shell DLL | Accepted | The update check and its settings are removed from the DLL. A manual check may live in the app only. |
| ADR-002 | `System.IO.Compression` instead of SharpZipLib and Ionic.Zlib | Accepted | Use the built-in `ZipArchive` and `ZLibStream` behind a layer that limits entry size, compression ratio and depth. Works under NativeAOT. |
| ADR-003 | WebP decoding inside the DLL | Accepted, amended by ADR-026 | libwebp 1.6.0, called by `WebPImage`. |
| ADR-004 | Hosting model | Accepted (owner) | H2: icon, thumbnail, info tip and `IExplorerCommand` handlers in one NativeAOT DLL. Preview, classic commands and the app run out of process. See [below](#measurements-behind-adr-004). |
| ADR-005 | Base of the work | Accepted (owner) | Build on the maintainer fork `nkh0472/apkshellext`, v4.2.0 (`83a7c11`), tagged `baseline-maintainer`, on branch `modernize`. |
| ADR-006 | Keep the identifiers | Accepted | Same handler CLSIDs, settings key `HKCU\SOFTWARE\ApkShell` and value names, for a clean upgrade. |
| ADR-007 | Where the spike lives | Superseded | The spike was kept in `spikes/hosting`. It is now removed from the tree and kept under the git tag `spike-hosting`. |
| ADR-008 | Comment rule for inherited code | Superseded | Inherited files were brought in line in 5.0.0; the rule now covers all first-party code. Long explanations moved to `docs/architecture.md`. |
| ADR-009 | Explorer tests in Windows Sandbox only | Accepted (owner) | Every Explorer registration of the DLL happens inside Windows Sandbox, never on the main machine. |
| ADR-010 | NativeAOT inventory | Accepted | Parsers and SVG.NET build under NativeAOT without trimming warnings. WinForms is removed from the DLL path, and a few `Marshal`/`Assembly.Location` calls are replaced. |
| ADR-011 | Core layout and tests | Superseded by ADR-025 | `ApkShell.Core` links the files of `ApkShell/` instead of moving them. Differences stay in `#if NETFULL`. NUnit 5 for the net10 tests. |
| ADR-012 | No SharpShell; generated COM | Accepted | The DLL uses `[GeneratedComInterface]`, `[GeneratedComClass]` and `StrategyBasedComWrappers`. Commands that need a window move to the app or the CLI. |
| ADR-013 | IPA icons and `Assets.car` | Accepted | Do not parse `Assets.car`. When the plist icon is small, use `iTunesArtwork@2x` or `iTunesArtwork` from the package root. |
| ADR-014 | Preview handler | Accepted | `IInitializeWithFile` in `prevhost.exe`, drawn with GDI without WinForms, mirrored for RTL. New CLSID `{3E468362-BB85-4A2C-8045-B7FE66954FDB}`. |
| ADR-015 | Properties tab or property handler | Accepted, done in ADR-021 | A property handler (`IPropertyStore`) with system properties, not a properties tab. It needs machine-wide registration. |
| ADR-016 | Windows 11 top-level menu | Accepted (owner), updated by ADR-018 and ADR-020 | Classic menu first, top-level menu later. The MSIX package identity now provides the top-level menu, so no sparse package is needed. |
| ADR-017 | CLI, ADB and QR sharing | Accepted | `apkshellext.exe` with System.CommandLine. ADB through the local `adb.exe` with argument lists. QR sharing with a one-file server on a private LAN address. |
| ADR-018 | Package the app as MSIX now | Accepted (owner) | The app ships as MSIX with a package identity. Development builds are unsigned. Settings stay in the real HKCU. |
| ADR-019 | Windows 11 only | Accepted (owner) | Minimum version 10.0.22000, x64. Windows 10 is dropped from the modern edition docs. |
| ADR-020 | Where Explorer handlers are registered | Accepted (owner) | The package declares thumbnail, preview and the Windows 11 menu. The app offers a per-user option for the icon and info tip handlers, which a package cannot declare. |
| ADR-021 | Explorer columns | Accepted | Windows ignores the packaged property handler unless `HKLM\...\PropertySystem\PropertyHandlers\<ext>` names its CLSID. An app option writes those values after an administrator prompt. The packaged COM class still loads the DLL, so package updates need no change. |
| ADR-022 | Handlers when another app is the default | Accepted | On Windows build 26300, Explorer ignores the packaged thumbnail and property handlers of a type whose default app is another package. The app options also register both classes under HKCU, which works for any default app. |
| ADR-023 | Logs in the user's own folder | Accepted | Log lines name the user's files, so they are kept in `%LOCALAPPDATA%\ApkShell\Logs` and not in the shared Public folder. The package excludes `%LOCALAPPDATA%\ApkShell` from file virtualization, so the app and Explorer use the same file. |
| ADR-024 | 4.x on its own branch | Superseded by ADR-028 | 4.x gets fixes only, so its DLL, scripts, tests and CI jobs live on `maintenance/4.x`. The shared sources no longer need `#if NETFULL`, which ends that part of ADR-011. |
| ADR-025 | `src/` and `third_party/` | Accepted | First-party projects are in `src/`, vendored code in `third_party/`. `ApkShell.Core` owns its files, so nothing is linked from an old folder (replaces the rest of ADR-011). |
| ADR-026 | Own readers for plist and WebP | Accepted | The app only read plists and only decoded WebP, so `Plist` and `WebPImage` replace two vendored libraries of 3,200 lines. |
| ADR-027 | https for shared files | Accepted (owner) | The share server uses TLS with a new self-signed certificate for each share, so phones show a warning once. No public certificate can name a private address, and installing our own root on phones is not acceptable. The PC greets the local network first, because some networks lose the ARP broadcast of a phone. |
| ADR-028 | End of 4.x support | Accepted (owner) | 4.x gets no more changes here and the branch `maintenance/4.x` is deleted. It had no commit of its own: its last state is the tag `v5.4.0`. Windows 10 has no supported edition, see ADR-019. |

## Measurements behind ADR-004

Measured on 2026-12-19 with 5000 calls on a 250 KB APK, in a harness outside Explorer.

| Measure | CLR in process | NativeAOT (chosen) | Shim and worker process |
|---------|----------------|--------------------|-------------------------|
| First call | 129–141 ms | 21 ms | 230–305 ms |
| Median call | 7.6–8.0 ms | 7.0–7.2 ms | 8.0–8.5 ms |
| Working set | 43.1 MB | 23.3 MB | 19.8 MB and the worker |

A process cannot load a second CoreCLR version (`0x800080A5`), so the first option breaks other .NET extensions.
The third copied the whole package on each call. The code is in the tag `spike-hosting` and the full page in `v5.4.0`.

## Related

- [../architecture.md](../architecture.md): how the decisions show up in the code.
