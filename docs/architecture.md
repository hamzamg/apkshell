# Architecture

This page describes 6.x. The 4.x edition, no longer supported, is described in the tag
[`v5.4.0`](https://github.com/hamzamg/apkshell/blob/v5.4.0/docs/legacy/architecture.md).

## Projects

| Project | Output | Role |
|---------|--------|------|
| `ApkShell.Core` | class library (net10) | Package readers, imaging, settings, the menu model, preview rendering and the per-user handler registration. |
| `ApkShell.Native` | `ApkShell.Native.dll` (NativeAOT) | COM server loaded by Explorer: icon, thumbnail, info tip, preview, property, classic menu and Windows 11 menu. |
| `ApkShell.Cli` | `apkshellext.exe` (NativeAOT) | Command line tool. See [cli.md](cli.md). |
| `ApkShell.App` | MSIX package (WinUI 3) | Desktop app. It also carries the shell DLL and declares its handlers. |
| `third_party/` | none | SVG.NET sources, compiled into `ApkShell.Core`, and the native libwebp DLLs. |
| `tests/*` | test projects and tools | See [testing.md](testing.md). |

All net10 projects import `eng/Modern.props`: target `net10.0-windows`, platform x64 or ARM64, central package versions
from `Directory.Packages.props`, and AOT/trimming warnings treated as errors. `version.txt` is the single version
source.

## Layering

```mermaid
flowchart TD
    subgraph Core["ApkShell.Core"]
        Formats["Formats<br/>APK, AAB, IPA, APPX, HAP readers, ARSC and AXML parsers"]
        Imaging["Imaging<br/>safe archive, package images, XML drawables"]
        Menu["Shell<br/>command catalog, info tip"]
    end
    Vendored["third_party<br/>SVG, libwebp"]
    Native["ApkShell.Native"]
    Cli["ApkShell.Cli"]
    App["ApkShell.App"]
    Vendored -- "compiled into" --> Core
    Menu --> Formats --> Imaging
    Core --> Native
    Core --> Cli
    Core --> App
    Cli -- "Adb.cs, ShareServer.cs linked" --> App
    Native -- "published DLL copied into the package" --> App
```

Rules:

- The parsing layer (`Formats`, `Imaging`) must not reach into the shell or COM layer.
  `eng/check-layers.ps1` checks this in CI.
- Nothing that runs inside Explorer may use the network or show a window (ADR-001, ADR-012).
  Commands that need a window run in the app or the CLI.

## Hosting model

The shell DLL is built with NativeAOT (`PublishAot`, `NativeLib=Shared`). This is ADR-004 in the
[decision records](decisions/README.md).

- No CLR is loaded into Explorer or any other host process, so no conflict with other .NET extensions.
- The DLL depends only on Windows system libraries.
- COM interfaces use `[GeneratedComInterface]` and `[GeneratedComClass]` with `StrategyBasedComWrappers`.
- `DllGetClassObject` and `DllCanUnloadNow` are exported with `[UnmanagedCallersOnly]`.
  `DllCanUnloadNow` returns `S_FALSE`: the DLL stays loaded.
- Every library compiled into the DLL must build without AOT or trimming warnings.

## COM handlers

The CLSIDs come from `src/ApkShell.Native/Exports.cs`. The first four and the classic menu keep the 4.x
values, so an upgrade can find and remove the old registration (ADR-006).

| Handler | CLSID | Interfaces | File types | Registered by |
|---------|-------|------------|------------|---------------|
| Icon | `{1F869CEE-4FDA-35D9-896F-43975A87D1F6}` | `IPersistFile`, `IExtractIconW` | all 11 | app option (HKCU) |
| Info tip | `{946435A5-FE96-416D-99DB-E94EE9FB46C8}` | `IPersistFile`, `IQueryInfo` | all but `.aab` | app option (HKCU) |
| Thumbnail | `{D747C5A7-2F66-4B7D-8301-8531838E4ED3}` | `IInitializeWithStream`, `IThumbnailProvider` | `.apk`, `.ipa`, `.appx`, `.msix`, `.appxbundle`, `.msixbundle`, `.hap` | MSIX manifest and app option (HKCU) |
| Preview | `{3E468362-BB85-4A2C-8045-B7FE66954FDB}` | `IInitializeWithFile`, `IObjectWithSite`, `IOleWindow`, `IPreviewHandler`, `IPreviewHandlerVisuals` | all 11 | MSIX manifest |
| Classic menu | `{DCB629FC-F86F-456F-8E24-98B9B2643A9B}` | `IShellExtInit`, `IContextMenu` | all but `.hap` | Sandbox test scripts only |
| Windows 11 menu | `{0B6C1F2A-7D34-4E5B-9A18-3C2D4E5F6071}` | `IExplorerCommand` | all 11 | MSIX manifest |
| Property | `{CED1AC15-700D-4B8A-8489-A241284D6D9B}` | `IInitializeWithStream`, `IPropertyStore`, `IPropertyStoreCapabilities` | same as thumbnail | MSIX manifest and app option (HKLM list, HKCU class) |

"All 11" means `.apk`, `.apks`, `.apkm`, `.xapk`, `.aab`, `.ipa`, `.appx`, `.msix`, `.appxbundle`, `.msixbundle` and `.hap`.

The property handler fills the Explorer columns: Title, Subject, File version, Product version and Company.
Windows ignores the packaged declaration unless
`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\PropertySystem\PropertyHandlers\<ext>` names the CLSID.
A package cannot write that key, so an app option does it after an administrator prompt (ADR-021).

The preview handler runs in `prevhost.exe`, not in Explorer (ADR-014). The script registration sets the
64-bit prevhost AppID `{6d2b5079-2f0b-48dd-ab7f-97cec514d30b}`.

The Explorer menu leaves out the commands that need a window: CSV export, XML extraction and preferences
(`ShellMenu.NeedsWindow`). The app and the CLI provide them.

## How Explorer renders an icon

```mermaid
flowchart TD
    Reg["Registration<br/>MSIX manifest, or HKCU keys written by the app option"]
    Lookup["Explorer finds the handler CLSID<br/>under SystemFileAssociations for the extension"]
    Load["COM loads ApkShell.Native.dll<br/>and calls DllGetClassObject"]
    Factory["Class factory creates IconHandler"]
    Path["IPersistFile.Load gives the file path"]
    Extract["IExtractIconW.Extract asks IconRenderer for each size"]
    Cache{"Cached?<br/>key: path, write time, length, size, drawing settings"}
    Factory2["PackageReaderFactory.Create<br/>reader chosen by extension"]
    Chain["PackageImages<br/>finds the icon the manifest names"]
    Decode["Decode PNG, WebP via libwebp, or VectorDrawable via SVG"]
    Out["Resize, optional overlay, HICON to Explorer"]
    Generic["Generic platform icon"]
    Reg --> Lookup --> Load --> Factory --> Path --> Extract --> Cache
    Cache -- "yes" --> Out
    Cache -- "no" --> Factory2 --> Chain --> Decode --> Out
    Chain -- "nothing readable" --> Generic
```

A failure while an icon is read is logged, and the next candidate is tried.
The icon cache holds 64 entries.

## Registration

### MSIX package

`src/ApkShell.App/Package.appxmanifest` declares the DLL as a COM surrogate server with four classes:
thumbnail, preview, property and Windows 11 menu. File type associations attach the preview to all types, and
the thumbnail and property handlers to the types in the table above. `windows.fileExplorerContextMenus` adds the Windows 11 verb. Windows adds all of this on install
and removes it on uninstall. The package needs Windows 10.0.22000 or later (ADR-019).

### Per-user option (ADR-020)

An MSIX manifest cannot declare an icon handler or an info tip handler.
The app's Settings page has the option **Icons and tooltips in every Explorer view**.
It writes these keys for the current user only, through `PerFileHandlers` in `ApkShell.Core`:

- `HKCU\Software\Classes\CLSID\{clsid}\InprocServer32` pointing to the DLL inside the package folder.
- `HKCU\Software\Classes\SystemFileAssociations\<ext>\ShellEx\IconHandler` and the info tip slot
  `{00021500-0000-0000-C000-000000000046}`.
- `DefaultIcon` set to `%1` when the extension has none.

Every key it writes carries an owner value, and removal deletes only owned keys.
After a package update the path changes; the app rewrites it the next time it starts.
Without the option, Explorer shows the real icon only for the types with a thumbnail, from the Medium icons
view up.
Turn the option off before uninstalling the app; otherwise the keys point to a removed DLL.

### Settings key

Settings live in `HKCU\Software\ApkShell`. The app, the DLL and the CLI share them.
The manifest excludes this key and the keys of the per-user option from registry virtualization, so
Explorer reads the same values the app writes.

Some values: `EnableThumbnail`, `SupportAdaptiveIcon`, `AdaptiveIconMask`, `ShowOverLayIcon`, `ShowIpaIcon`,
`ShowAppxIcon`, `ShowMenuIcon`, `ShowGooglePlay`, `ShowAmazonStore`, `ShowAptoide`, `ShowApkMirror`,
`ShowAppleStore`, `ShowMSStore`, `DebugLog`, `RenamePattern`, `ToolTipPattern` and `Language`.
Feature switches accept `True`/`False`, `1`/`0` and `yes`/`on`.
`WindowWidth`, `WindowHeight` and `WindowMaximized` hold the app's last window size, in units of 1/96 inch.

## Out-of-process features

| Feature | Where | Notes |
|---------|-------|-------|
| ADB install, uninstall, pull | CLI and app | Runs the local `adb.exe` with an argument list; never downloads it (ADR-017). |
| Installed apps on a device | App | Reads each app's name from its manifest and string table over `adb`. The names are kept in `%LOCALAPPDATA%\ApkShell\app-names.json`. |
| LAN sharing with QR | CLI and app | One file on a random 128-bit path, private LAN address, stops after the first download or a timeout. |
| CSV export, XML extraction | CLI and app | Not in the Explorer menu. |
| Cache repair | CLI | `apkshellext repair`. |

## Parser safety limits

Code comments are one line, so the reasoning behind the parser limits lives here.

- `SafeArchive` reads every ZIP as hostile input inside `explorer.exe`.
  - A deflate stream cannot expand more than 1032:1, so a larger ratio marks a zip bomb.
    The approach follows [apk-info](https://github.com/delvinru/apk-info) (Apache-2.0).
  - `MAX_ENTRIES` is 65,535. In a corpus of 87 real packages the largest had 15,349 entries
    (`com.csair.mbp`), the next 10,074 (`com.ubercab`).
  - Total reads stop at 1 GiB (`MaxTotalReadBytes`).
  - A `0xFFFFFFFF` size with no ZIP64 record counts as unknown, so only the hard cap bounds it.
- `SafeArchive.OpenNested` reads an uncompressed container inside a bundle in place (`StoredEntryStream`). A compressed
  one is copied to memory, up to 512 MiB.
- `TocPb` reads the path below in the `toc.pb` of `.apks` bundles:
  `BuildApksResult.variant(1)` down to `Int32Value.value(1)`, after apk-info's `toc.rs`.
  Split `.apks` files report MinSdk 21 because Android supports split APKs from API 21.
- `BuiltInIcons` draws the badges and store marks from the SVG files in `src/ApkShell.Core/Resources`, and the other icons
  from the icon font of Windows (Segoe Fluent Icons, or Segoe MDL2 Assets on Windows 10). No font ships with it.
- `ApplePng` turns the PNG form that Xcode writes into standard PNG and corrects its colours. It stops when the
  data unpacks to more pixels than the header declares.
- `Plist` checks the depth of an XML plist before it builds the document, because `XmlNode.InnerText` recurses.
- `ResStringPool` decodes each string once and stops after 64 MiB. `AxmlParser` limits the depth, the attributes
  of one element and the total length of the names in the document it builds.
- The SVG library in `third_party/SVG` holds only what `VectorDrawableToSvg` writes. It refuses a DTD and cannot open
  another file or address. Its DPI setting is shared by the whole process, so renders take a lock.
- `SvgWork` estimates the cost of each fill, stroke and clip before GDI+ gets it, because a GDI+ call cannot be stopped.
  It also stops one drawing after 2 seconds. `ClipLimits` crops a clip that is much larger than the icon.
- `<shape><size>` canvases are clamped before a `Bitmap` is created, and `adb` runs with a
  10-minute timeout that kills the whole process tree.

## See also

- [decisions/README.md](decisions/README.md): all decision records.
- [building.md](building.md), [installing.md](installing.md), [testing.md](testing.md).
