# Architecture of the 4.x edition

This page describes the .NET Framework 4.8 shell extension in `ApkShell/`: source layout, COM interop,
registration and the context menu. The modern edition is in [../architecture.md](../architecture.md).
To build this edition, see [building.md](building.md).

## 1. Source layout

Sources are grouped by responsibility; the project root keeps only what every layer uses.
Everything else keeps its path: the vendored trees, `Properties\`, `Resources\`,
`Preferences.resx`, the `LibWebP\` natives and the signing keys.
`eng\check-layout.ps1` (9 root files + 19 language folders) and `eng\check-size.ps1` only
report — the publish folder stays flat.

```
ApkShell\
  Shell\          the four COM handlers (context menu, icon, info tip, thumbnail)
  Formats\        IPackageReader + PackageReaderFactory, the six readers, AXML/ARSC parsers, the signing-block reader
  Imaging\        IArchive/SafeArchive, the IIconSource chain + decode limits, vector drawables
  Diagnostics\    ErrorLog, ModuleInitializer, DbgLog
  Preferences\    the WinForms settings form + designer (Preferences.resx stays at the root)
  Vendor\         net48 polyfills (SharpZipLibShim, ModuleInitializerAttribute)
  Utility.cs      stays at the root: every layer uses it
  Interop\        COM/PInvoke declarations (section 2)
  Registration\   registration/unregistration (section 2)
  PlistCS\ PNGDecrush\ WebP-wrapper\ SVG\ LibWebP\ Properties\ Resources\
```

**Namespaces are unchanged by that layout** (`ApkShell`, `ApkShell.Compression`,
`ApkQuickReader`, …). Moving `Preferences` into an
`ApkShell.Preferences` namespace would collide with the existing `Preferences` type
(and with the namespace name itself), and renaming the rest would touch the COM
ServerRegistration/ProgID contract for no behavioural gain.

`Preferences.resx` keeps both its path and its `ApkShell.Preferences.resources` manifest
name; its `DependentUpon` metadata must stay absent, otherwise MSBuild fails with MSB3041
while deriving that name.

## 2. Interop and the registration layer

The four CLSIDs registered with the shell are served by the handlers in
`ApkShell\Shell\Native`, which implement the shell interfaces directly. `install*.bat` /
`update.bat` register them with `regasm`, and `ShellRegistrar` writes the same keys from managed
code. `Interop\` declares the interfaces the shell calls; `Registration\` owns the keys.

### 2.1 Declaration rules (`Interop\`)

The layer is hand-written; no CsWin32 and no source generators (`[ComImport]` + `[PreserveSig]`
+ explicit `DllImport`s only), so the file is greppable and the build stays net48-only.

- **One flat interface per COM interface, no interface inheritance.** Each interface inherits
  `IUnknown` implicitly and re-declares *every* vtable slot it needs, in vtable order. The CLR
  emits inherited methods ahead of the declared ones, so an
  `IContextMenu3 : IContextMenu2` chain lands `HandleMenuMsg2` in the wrong slot (probe: crash
  in `0xC0000005`). Because of that, `IContextMenuFlat`, `IContextMenu2Flat` and
  `IContextMenu3Flat` are three *independent* interfaces with their own IID — a server can
  implement all three so `QueryInterface` succeeds along any of the three paths.
- **Every slot is `[PreserveSig]`.** Without it the CLR translates a failure `HRESULT` into a
  `COMException` and drops the return value; shell callbacks return `HRESULT`s (and
  `QueryContextMenu` returns an item count in the low word) that the caller inspects.
- **IIDs are the real ones.** A flattened `IContextMenu3` must declare
  `bcfce0a0-ec17-11d0-8d10-00a0c90f2719`; `000214e4-…` is `IContextMenu` and would be returned by
  `QueryInterface` for the *wrong* shape.
- **Structs use natural alignment — no `Pack`.** The Win32 headers use default alignment;
  `Pack = 4` (a common copy/paste) mistranslates `FORMATETC`, `STGMEDIUM`, `MENUITEMINFO` on x64.
  Sizes are pinned by test instead (x64 / x86): `FORMATETC` 32/20, `STGMEDIUM` 24/12,
  `CMINVOKECOMMANDINFO` 64/40, `…INFOEX` 104/64, `MENUITEMINFO` 80/48, `PROPERTYKEY` 20/20.
- **Callers use the raw vtable** (`ComObject`: read `vtable + slot * IntPtr.Size`, then
  `Marshal.GetDelegateForFunctionPointer`). Never `Marshal.ReleaseComObject` a pointer the shell
  handed us through `IShellExtInit.Initialize` — that releases the shell's own reference.
- **`RtlGetVersion` is the only trustworthy build source.** Without a manifest
  `Environment.OSVersion` reports 6.2 on Windows 10/11; `ntdll!RtlGetVersion` returns the real
  build.

`Interop\ComLayout.cs` holds the contract table (13 interfaces × vtable slot names, 8 structs ×
sizes/offsets) and `Verify()` returns a human-readable violation list; `InteropLayoutTests`
asserts it is empty and additionally pins every IID, every slot order and `PreserveSig`.

### 2.2 The registrar (`Registration\`)

`ShellRegistrar.Register(RegistrationScope, string dllPath, RegistrationOptions)` and
`Unregister(scope, options)` write the same keys `regasm /codebase` does (CLSID root default =
ProgID, `InprocServer32` with `mscoree.dll` + `Class` + `Assembly` + `RuntimeVersion` +
`ThreadingModel=Both` + `CodeBase`, the version sub-key, `ProgId`, and the class's `ProgID`
plus its `CLSID` sub-key), then the association slots from `ShellGuids.AppliesTo` (icon for all
eight extensions, info tip and context menu except `.aab`, thumbnail only `.apk`), and the
`DefaultIcon` placeholder with the `SharpShell_Backup_DefaultIcon` backup semantics of
`install_user.bat` (back up once, never over an existing backup, never back up `%1` itself).
`ShellGuids.cs` is the single source of truth for the four handler CLSIDs, the command CLSID,
the four ProgIDs, the eight extensions and every key/value name; the `.bat` files still carry
their own copies.

- **Scopes.** `Machine` = `HKLM\SOFTWARE\Classes` (plus `SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved`,
  only for a real machine install); `User` = `HKCU\Software\Classes`.
- **Per-user needs both registry views.** Every write is mirrored into the `Wow6432Node` tree
  (`HKCU\Software\Classes\Wow6432Node\Classes\…`, `HKLM\SOFTWARE\WOW6432Node\Classes\…`), because
  a 32-bit host that resolves a per-user CLSID reads the 32-bit view only — without the mirror
  `CoCreateInstance` fails with `0x80040154` (measured on a real per-user install). The registrar always opens `RegistryView.Registry64` and writes the
  32-bit tree through its explicit `Wow6432Node` path, so behaviour is the same in a 32-bit and a
  64-bit host.
- **Windows 11 commands are gated on the real build.** On 22621 and later the registrar writes
  the verb key `{class}\shell\ApkShell` with `ExplorerCommandHandler` =
  `{0B6C1F2A-7D34-4E5B-9A18-3C2D4E5F6071}` and `MultiSelectModel` = `Player` (activate once with
  the whole selection), and registers that CLSID as a COM server with the same
  `InprocServer32` shape as the four handlers but no `ProgID`, because a verb names its class id.
  Both writes are behind `RtlGetVersion().BuildNumber >= 22621`; `RegistrationOptions.BuildNumber`
  / `ExplorerCommandBuildThreshold` exist so tests can exercise both sides of the gate on any
  machine. The four classic slots are untouched, so a Windows 10 machine and the Windows 11
  "show more options" list keep the old path. Older releases put the same value under
  `{class}\ShellEx`; `Register` and `Unregister` remove that value only when it is ours.
  `regasm /regfile` registers the command CLSID on every build because it iterates every
  `ComVisible` class; the block alone is inert, nothing points at it until the verb key exists.
- **Check the 4.x Windows 11 menu by hand.** The tests cover the registry shape, the vtable and the
  command's return values, not what Explorer draws. Before a release, install on a Windows 11 machine
  and confirm: the verb appears in the main context menu for a `.apk`, its subcommands open, a
  selection without a supported file hides it, and a multi-selection still activates once.
  Submenus inside a subcommand are the known risk: Explorer does not support a subcommand that
  has subcommands of its own, and the dump/store groups are such submenus.
- **Idempotent and symmetric.** A second `Register` produces a byte-identical tree (only the
  keys it still needs to create are reported in `RegistrationReport.KeysWritten`); `Unregister`
  removes exactly what `Register` wrote, and restores a `DefaultIcon` it had displaced.
  Stale version sub-keys under `InprocServer32` are pruned on every `Register` (current-version
  only, matching the existing `CustomRegisterFunction`). The five server class ids (four handlers
  plus the command) are also removed from the three `Shell Extensions\Blocked` lists on `Register`;
  a per-user run silently skips the machine lists it cannot open.
- **`RegistrationTarget` isolates the registry.** `RegistryTarget.ForScope` returns the real
  roots; `RegistryTarget.Sandbox(rootPath)` returns the same shape under `HKCU\Software\<root>`,
  which is how `ShellRegistrarTests` and the equivalence harness run without touching a real
  install.

Equivalence was checked by materialising `regasm /codebase /regfile` into a sandbox root,
replaying the `install_user.bat` association loop there, and diffing that tree against
`ShellRegistrar.Register(User, dll)` under a second sandbox root: 103 value records on each side,
zero differences after normalising `CodeBase`/`Assembly`, and the `Wow6432Node` mirror is a
faithful copy of the 64-bit tree (the reference tree has no mirror at all).

### 2.3 Relation to the `.bat` installers

`install.bat`, `install_user.bat` and `update.bat` are **unchanged** and still do the `regasm` +
association work themselves; the registrar is what the `[ComRegisterFunction]` hooks call, so a
`regasm` install and a registrar install write the same keys. The registrar is the only writer of
the Windows 11 verb, which is why the installers do not check it: a build-aware `reg`
probe in batch would duplicate the gate. `uninstall.bat` and `uninstall_user.bat` did gain the
verb: both sweeps delete the command CLSID, and a `:dropverb` subroutine deletes
`{class}\shell\ApkShell` only when the class id in it is ours, so a machine where another
product took the verb over keeps it. That also covers the per-extension fallback path, where no
`regasm` ran and the class may still have to be removed as an invented one. Two deliberate
differences from `uninstall_user.bat`'s sweep are documented
above: `Unregister` does not run the global `sweepzoo`/`:cleancls` cleanup (it only reverses
`Register`), and it deletes an installer-invented `\<ext>.1` class only when nothing but the
default value remains under it.

### 2.4 The handlers and their hooks

The four handlers are classes in `Shell\Native\` (`IconHandlerNative`, `InfoTipHandlerNative`,
`ThumbnailHandlerNative`, `ContextMenuHandler`). They implement the shell interfaces directly and
call the renderers in `Shell\` (`IconRenderer.cs`, `InfoTipRenderer.cs`, `ThumbnailRenderer.cs`), so
icons, tip text and thumbnails come from one pipeline per kind.

Each native class carries a `[ComRegisterFunction]`/`[ComUnregisterFunction]` pair that forwards
to `ShellRegistrar.RegisterAssembly`/`UnregisterAssembly` with the machine scope: regasm writes
`HKCR`, the machine hive, and `/regfile` never runs the hook - which is what the per-user
installer relies on.

The four registered class ids are served by the handlers, and the registrar writes those
type names too, so an installation the registrar makes resolves the same class regasm names.
Against `regasm /codebase /regfile` for the same build: 56 server records on both sides, no key
written by only one of them, and no differing value.

## 3. The context menu: one model, one front end

The menu is described as data first and rendered second, so the menu the shell sees is a
rendering of the model, not a parallel list of its own.

**The model (`Shell\Commands\`).** `CommandCatalog.Build(selectedPaths)` reads the HKCU
settings, localises, opens the one reader a single selection needs and returns a
`CommandModel`: a tree of `CommandItem`s in pre-order, each carrying `Index` (its offset from
`idCmdFirst`), `Text`, `Verb`, `HelpText`, `Action`, `Icon`, `Enabled`, `IsSeparator` and
`Children`. Nothing in the folder touches WinForms; the UI-adjacent pieces are
`CommandActions` (runs the rename, CSV export, copy, XML extraction, store and preferences commands),
`CommandIconResolver` (turns an icon token into a `Bitmap`) and `Shell\StaUiHost.cs` (runs the
Preferences window, the CSV save dialog with its progress window, the folder picker and the XML
entry prompt on a dedicated STA thread with a message pump, so a menu query never loads the UI
stack).

**Extracting information.** `Shell\Commands\CommandCatalog.cs` builds an `Extract information`
submenu that holds up to three items: `Export` when `PackageReaderFactory.GetAppType` accepts at
least one selected path, and the two XML extraction entries when at least one selected path is an
`.apk`. The parent is added only when it has a child, so a selection of only unsupported files has
neither the submenu nor the CSV item, and an `.aab` selection gets the submenu with just the CSV
item. Invoking the export opens a `SaveFileDialog` (default `apk-info.csv`) on the STA thread and
then writes the file on a thread-pool thread, so a large selection never blocks the menu.
`Formats\PackageCsvWriter.cs` writes the table: UTF-8 with a BOM and CRLF because Excel is the
main reader, RFC 4180 quoting, one row per selected path in selection order, and the fixed columns
`File`, `Folder`, `AppName`, `Package`, `Version`, `Revision`, `Publisher`, `AppID`, `Type`,
`MinSdk`, `TargetSdk`, `Debuggable`, `Packer`, `Verdict`, `Evidence`, `SizeBytes`, `Sha256`,
`Xxh3`, `Modified`, `Status`. `Verdict` is `Info`, `Suspicious` or `Tampered`, and `Evidence` is the
one-line reason(s) behind it (`; `-joined, at most three, empty for `Info`); both cells stay blank
when a reader cannot answer, and a verdict never changes `Status`. `Status` is `ok`, `unsupported type`,
`unreadable` or `cancelled`; a mixed selection keeps every path as a row, so the CSV explains what
was skipped, and a file whose hashes cannot be read keeps those two cells blank with `unreadable`
in `Status`. The progress window reports the running count and cancels through a
`CancellationToken`; a write failure goes to `ErrorLog` and to a message box, never across the COM
boundary.

**Copying the selection.** A `Copy info` submenu follows the rename item. It is built from the
same single-reader pass and offers `Copy File Path`, `Copy App Name`, `Copy Package Name` and
`Copy Version`; an item exists only when some selected file can fill it, so a selection of only
unsupported files still offers the path, and a selection that fills nothing gets no submenu.
`Formats\PackageClipboardText.cs` produces the text — one line per file in selection order,
CRLF between lines and no trailing break — and the version line follows the CSV rule
`Version (Revision)`. The write runs on the STA thread through `StaUiHost.SetClipboardText`,
because the clipboard can only be owned by an STA thread; a reader or clipboard failure is
logged and never crosses the COM boundary.

**Ids and verbs.** `CommandIds` fixes the range (`First = 0`, `MaxItems = 0x100`); the menu
writes `wID = idCmdFirst + Index` and separators carry no id at all, which is what the previous
implementation produced. `CommandVerb` names every command `ApkShell.<Name>`; `GCS_VERBW`
returns that string for a command id and `E_FAIL` for a parent, a separator or an id the menu
never handed out. `InvokeCommand` accepts the verb or the integer verb (the offset from
`idCmdFirst`, with the absolute id tolerated), runs the same `Action` the WinForms adapter runs,
treats parents, separators and disabled entries as successful no-ops, and returns `E_FAIL` for
anything it does not know. A zero verb pointer means "the default item" and is refused: this
menu has no default item.

**Why a native `HMENU`.** The shell hands a context menu handler an `HMENU` and expects the
items to be inserted into it. Building that menu directly with `CreatePopupMenu` /
`InsertMenuItemW` / `DestroyMenu` keeps the COM entry free of WinForms (measured: a menu query
loads eight assemblies and none of them is `System.Windows.Forms`), keeps the ids and verbs
under our control, and avoids the conversion defects of the previous path (a 0-based id counter,
and `IContextMenu2/3` re-declared without `[PreserveSig]`, which reports `S_OK` where the
handler returned `E_FAIL` and drops the item count). Menu bitmaps are cached per icon token and
size for the process lifetime, because an `HBITMAP` handed to `InsertMenuItemW` must outlive the
menu. `QueryContextMenu` returns the item count in the low word, one less than the previous
wrapper reported for the same menu.

Each native handler owns the class id it serves: it is the only declaration of that CLSID, so a
harness that activates it activates exactly the class the shell activates.
