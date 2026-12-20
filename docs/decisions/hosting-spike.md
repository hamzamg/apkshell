# Hosting spike (ADR-004)

The spike compared three ways to host a .NET shell handler in Explorer.
It led to ADR-004: the shell DLL is built with NativeAOT.

The spike code was in `spikes/hosting/`. It is no longer in the tree; get it with `git checkout spike-hosting`.

## Setup

- Date: 2026-12-19. Windows 11 build 26300, x64, .NET SDK 10.0.405, MSVC from Build Tools.
- Nothing was registered in Explorer. A standalone harness loaded each DLL with `LoadLibrary`, called
  `DllGetClassObject`, then called the interfaces directly.
- Samples were synthetic: `small.apk` (250 KB), `large.apk` (60 MB), `empty.apk` (0 bytes), a truncated file
  and a garbage file. No user files were used.
- Every variant ran the same logic: open the package with `ZipArchive`, decode a 512 px PNG with
  `System.Drawing`, scale it to 256 px and return a DIB section.

## Variants

| Variant | Content | Build |
|---------|---------|-------|
| **H1** | `ThumbnailProvider` with built-in COM (`[ComVisible]`, `[ComImport]`) through `EnableComHosting` (comhost.dll). Two copies: net10.0 and net8.0. | framework-dependent |
| **H2** | `ThumbnailProvider` (`IInitializeWithStream`, `IThumbnailProvider`) and `ExplorerCommand` (`IExplorerCommand`) with `[GeneratedComInterface]`, `[GeneratedComClass]` and `StrategyBasedComWrappers`. `DllGetClassObject` and `DllCanUnloadNow` exported with `[UnmanagedCallersOnly]`. | NativeAOT, `NativeLib=Shared` |
| **H3** | A NativeAOT shim copies the stream and sends it over a named pipe to a managed worker process. The worker starts on demand and exits after 30 seconds idle. | AOT shim + JIT worker |
| **Harness** | NativeAOT executable (no CLR, like Explorer). Measures time, memory, handles, GDI objects and threads; checks whether `coreclr.dll` is loaded and whether the file stays locked. | NativeAOT |

## Results

### Performance and resources (5000 calls, small.apk, 256 px)

| Measure | H1 (CLR in process) | H2 (NativeAOT) | H3 (shim + worker) |
|---------|---------------------|----------------|--------------------|
| CLR loaded in the host | **yes** (`coreclr.dll`, `hostfxr.dll`) | no | no |
| First call | 129–141 ms | **21 ms** | 230–305 ms (worker start) |
| Median | 7.6–8.0 ms | **7.0–7.2 ms** | 8.0–8.5 ms |
| p95 | 8.7–9.4 ms | **8.1–8.5 ms** | 9.0–9.5 ms |
| Private bytes after 5000 (start 3.9 MB) | 17.9 MB | 15.1 MB | 13.4 MB + worker |
| Working set after 5000 | 43.1 MB | **23.3 MB** | 19.8 MB + worker |
| Handles after 5000 (start 137) | 254 | 181 | 166 |
| Threads after load (start 5) | 10–13 | 6–7 | 5–6 |
| Growth from call 500 to 5000 | no visible leak | no visible leak (+1.8 MB, +1 handle) | no visible leak |
| Output | 2.1 MB + needs the .NET 10 Desktop Runtime | **one 2.1 MB DLL**, Windows libraries only | 2.1 MB shim + 162 KB worker + runtime |

### Large package (60 MB, 20 calls)

| | H1 | H2 | H3 |
|---|---|---|---|
| Median | 8.6 ms | **7.7 ms** | 88.5 ms |
| Private bytes after | 13.3 MB | 10.0 MB | **433.8 MB** |

The H3 shim copies the whole package for every call. Fixing that needs file handles or ranges instead of copies.

### Broken files (5 calls each)

| File | H1 | H2 | H3 | File free afterwards? |
|------|----|----|----|----------------------|
| empty (0 bytes) | clean failure `0x80070083` | clean failure `0x80070083` | clean failure `0x80131501` | yes |
| truncated | `0x80131501` | `0x80131501` | `0x80131501` | yes |
| garbage | `0x80131501` | `0x80131501` | `0x80131501` | yes |

No variant crashed or kept a lock on the file.

### Two extensions in one process

| Scenario | Result |
|----------|--------|
| H1 (net10), then H1 (net8) | **the second fails** with `0x800080A5`: a process cannot load a second CoreCLR version |
| H1 (net8), then H2 | both work |
| H2, then H3 shim (two NativeAOT DLLs) | both work |

With H1, our extension and any other .NET extension in Explorer would break each other, depending on load
order. Microsoft's "Guidance for Implementing In-Process Extensions" warns about this: managed in-process
extensions are not supported. This also likely explains the Chrome/Edge crash fixed in 3.0.0, because H1 loads a
CLR into any process that asks for an icon.

### Libraries under NativeAOT

- `ZipArchive`: works, no warnings.
- `System.Drawing.Common` 10.0.16 (GDI+): builds without trimming or AOT warnings and works in the harness.
- Generated COM and `StrategyBasedComWrappers`: work. `ComObject.FinalRelease()` releases the `IStream` at once,
  so the file is not locked.
- `IExplorerCommand` through H2: `GetTitle` and `Invoke` work from the harness.
- Build note: the ILCompiler needs `vswhere.exe` on `PATH` to find the MSVC linker.

## Not measured in the spike

These needed a virtual machine and were left for Windows Sandbox later:

- Explorer stability under load (folders with thousands of packages, `explorer.exe` and `dllhost.exe`).
- The Windows 11 top-level menu.
- Real coexistence with other .NET extensions inside Explorer.

## Outcome

ADR-004 chose **H2** for every handler loaded in process: thumbnail, icon, info tip and `IExplorerCommand`.
The preview handler, the classic menu commands that need a window, and the app run out of process.

Reasons:

1. No CLR in Explorer, browsers or file managers.
2. Fastest first call (21 ms against about 135 ms for H1 and 270 ms for H3) and half the working set of H1.
3. No version conflict with other .NET extensions (H1 failed with `0x800080A5`).
4. One file with no runtime to install.

Costs: every library in the DLL must be AOT and trimming compatible, the DLL is never unloaded
(`DllCanUnloadNow` returns `S_FALSE`), and the build needs the MSVC linker.
H3 stays a fallback for one heavy task if it ever appears, not a general model.
