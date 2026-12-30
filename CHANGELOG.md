# Changelog

All notable changes to this project are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
5.0.0 and later are on the [Releases page](https://github.com/hamzamg/apkshell/releases). Release dates and notes for 4.x and earlier are on [nkh0472/apkshellext](https://github.com/nkh0472/apkshellext/releases).

## [Unreleased]

## [6.3.1] - 2026-12-31 (modern edition)

This release also carries 6.2.1 and 6.3.0. The Share page and its entry in the side bar keep their share icon.

### Added

- Aptoide joins the stores: an entry in the Explorer menu for `.apk` files, which searches for the package name, and a
  switch in Settings.

### Changed

- The APKMirror entry of the Explorer menu shows the mark of the site instead of a plain arrow.
- Settings shows the marks of the stores and the package badges beside their switches.
- The file card of the Share page, the "Share with QR" button of the inspector and the privacy page show the QR symbol.
- The package badges have a larger symbol and smaller text. APK shows the Android robot, IPA the Apple mark and MSIX the
  Windows mark.
- The store entries of the Explorer menu show the marks of Google Play, Amazon, the App Store and Microsoft again, now
  sharp at every size. The About page shows the GitHub mark.

## [6.3.0] - 2026-12-30 (modern edition)

It has no release of its own and ships with 6.3.1.

### Added

- Aptoide joins the stores: an entry in the Explorer menu for `.apk` files, which searches for the package name, and a
  switch in Settings.

### Changed

- The APKMirror entry of the Explorer menu shows the mark of the site instead of a plain arrow.
- Settings shows the marks of the stores and the package badges beside their switches.
- Everything that shares by QR code shows the QR symbol: the Share page and its entry in the side bar, the button of the
  inspector and the privacy page.
- The package badges have a larger symbol and smaller text. APK shows the Android robot, IPA the Apple mark and MSIX the
  Windows mark.
- The store entries of the Explorer menu show the marks of Google Play, Amazon, the App Store and Microsoft again, now
  sharp at every size. The About page shows the GitHub mark.

## [6.2.1] - 2026-12-30 (modern edition)

It has no release of its own and ships with the next one.

### Changed

- The package badges have a larger symbol and smaller text. APK shows the Android robot, IPA the Apple mark and MSIX the
  Windows mark.
- The store entries of the Explorer menu show the marks of Google Play, Amazon, the App Store and Microsoft again, now
  sharp at every size. The About page shows the GitHub mark.

## [6.2.0] - 2026-12-26 (modern edition)

### Added

- New badges name the package type: APK, AAB, IPA and MSIX. They replace the Android, Apple and Windows logos, on the
  icon overlay and for a package without an icon of its own. An `.aab` has its own badge.

### Changed

- The Explorer menu uses the icon font of Windows, so its icons are sharp at every display scale and readable on a
  light and on a dark menu. The settings entry and the store list have icons of their own.

## [6.1.11] - 2026-12-26 (modern edition)

This release also holds the changes of 6.1.9 and 6.1.10, which had none of their own.

### Security

- A hostile `.ipa` could keep the program that showed its icon busy for many seconds. Explorer can be that program.
  An iOS icon that unpacks to more pixels than it declares is now refused. Please update.

### Fixed

- An icon without transparency in an `.ipa` could show red and blue swapped.
- The About page names every library that ships with the app: System.Drawing.Common was missing.

### Changed

- Our own reader of iOS icons replaces PNGDecrush. It gives the same pixels in about half the time, and the
  repository has no submodule left.
- The SVG library that draws vector icons is cut to half its size, and has no code left that opens another file.

## [6.1.10] - 2026-12-26 (modern edition)

It has no release of its own and ships with the next one.

### Fixed

- The About page names every library that ships with the app: System.Drawing.Common and PNGDecrush were missing.

## [6.1.9] - 2026-12-26 (modern edition)

It has no release of its own and ships with the next one.

### Changed

- The SVG library that draws vector icons is cut to half its size. Icons look the same.
- The library refuses a document type definition and has no code left that opens another file.

## [6.1.8] - 2026-12-26 (modern edition)

This release also holds the changes of 6.1.3 to 6.1.7, which had none of their own.

### Security

- A hostile `.apk` or `.aab` could freeze the program that showed its icon, with a vector icon made to draw slowly.
  Explorer can be that program. Such icons are now refused, and one icon has a time limit. Please update.

### Changed

- The tooltip, the columns and the other texts of an `.apk` are read about three times faster. Icons are faster too, most
  of all for a large uncompressed package inside `.apks`, `.xapk`, `.appxbundle` or `.msixbundle`.
- The type of Windows packages is `WindowsApp` or `WindowsAppBundle` in the CSV report, the command line output and the
  app. It was `WindowsPhoneApp` and `WindowsPhoneAppBundle`. A script that compares this value needs the new one.
- The readers of all package types are rewritten in fewer lines, with the same results.
- The pages describe 6.x only, and list every supported file type.

### Fixed

- Before the first setting was saved, each read of a setting wrote an error to the log.
- A split container with more than 1,000 APK files is refused before an install.

## [6.1.7] - 2026-12-26 (modern edition)

### Changed

- The type of Windows packages is `WindowsApp` or `WindowsAppBundle` in the CSV report, the command line output and the
  app. It was `WindowsPhoneApp` and `WindowsPhoneAppBundle`, also for desktop packages.
- All code is in the `ApkShell` namespace, and the build has no warnings.

## [6.1.6] - 2026-12-26 (modern edition)

### Changed

- The readers of `.apk` and `.aab`, and the code that finds and decodes icons, are rewritten in about half the lines, with
  the same results.
- Icons of iOS apps are converted faster.

## [6.1.5] - 2026-12-26 (modern edition)

### Changed

- The readers of `.ipa`, `.appx`, `.msix` and their bundles are rewritten in 40% fewer lines, with the same results.

## [6.1.4] - 2026-12-26 (modern edition)

### Changed

- The tooltip, the columns and the other texts of an `.apk` are read about three times faster: its string tables are
  decoded once.
- Icons and thumbnails no longer do work for a detailed log that is off.
- An uncompressed package inside a bundle (`.apks`, `.xapk`, `.appxbundle`, `.msixbundle`) is read in place, not copied to
  memory.

### Fixed

- Before the first setting was saved, each read of a setting wrote an error to the log.
- A split container with more than 1,000 APK files is refused before an install.

### Removed

- Unused code: the old "new version" text of the menu and a debug function.

## [6.1.3] - 2026-12-26 (modern edition)

Documentation only. It has no release of its own and ships with the next one.

### Changed

- The pages describe 6.x only, and list every supported file type.

### Removed

- The notes and changelog entries of 3.x and 4.x, and the page of the hosting measurements. They stay in the tag `v5.4.0`.

## [6.1.2] - 2026-12-26 (modern edition)

### Security

- A damaged or hostile `.ipa` could close the program that showed its icon, and a hostile `.apk` could freeze it.
  Explorer can be that program. Both are now refused or read within limits. Please update.
- An `AppxManifest.xml` with a document type definition is refused.

### Changed

- Support for the 4.x edition ended with 6.1.1, which had no release of its own.
- The pages link to the latest release instead of naming a version.

## [6.1.1] - 2026-12-26 (modern edition)

Documentation only. It has no release of its own and ships with the next one.

### Removed

- Support for the 4.x edition has ended and the branch `maintenance/4.x` is deleted. Its last source and its guide stay in
  the tag `v5.4.0`. Windows 10 has no supported edition in this project.

## [6.1.0] - 2026-12-26 (modern edition)

### Added

- The link of a shared file uses https, with a certificate made for that share only. The phone shows a certificate
  warning once: tap Advanced, then Proceed. A link typed with http is sent to the https one. `apkshellext share --http`
  keeps the old plain link.
- The Share page lets you choose the network when the PC has more than one, with the best one chosen first. It shows what
  to check when no phone has connected after 30 seconds.
- The Inspector shows the manifest in colours, like a code editor: elements, attributes, values and comments.

### Changed

- Every page starts beside the menu, on the left (on the right in Arabic), instead of moving to the middle or the far
  side of a wide window.
- The Share page offers app packages only, in the file window, for dropped files and for files sent by other pages.

### Fixed

- A phone on the same network could say that the address of a shared file is unreachable, when the network lost the
  request it sends to find the PC. While it waits for a phone, ApkShell now sends a tiny message to the addresses of the
  local network, so that the phone learns where the PC is.
- The address of a VPN or a virtual network adapter is no longer preferred to the one of the real network.

## [6.0.0] - 2026-12-26 (modern edition)

Version 6 completes the reorganization that began with 5.3.2. Settings and commands stay as they were.

### Added

- The detailed log is limited to about 30 MB: two files of 5 MB and 20 MB of icon pictures. A larger log from an
  earlier version is deleted at the next write.

### Changed since 5.3

- Updates are installed from inside the app, after their hash is checked.
- This branch holds the modern edition only. The 4.x edition has its own branch, `maintenance/4.x`.
- The projects are in `src/` and vendored code is in `third_party/`.
- The readers of Android, iOS and WebP data are rewritten in fewer lines, with one bounds-checked core.
- GitHub builds and publishes the releases. The package is still not signed, so it installs through Developer Mode.

## [5.4.8] - 2026-12-26 (modern edition)

### Added

- GitHub builds and publishes each release itself after all checks pass, and records where the files were built.
  `gh attestation verify <file> --repo hamzamg/apkshell` checks a download.

## [5.4.7] - 2026-12-26 (modern edition)

### Fixed

- Sharing a file no longer stops after 50 wrong requests, and a slow or silent device on the network no longer keeps
  the others waiting: up to 16 are served at the same time.
- `.hap` files without a resource index show their icon in Explorer.

## [5.4.6] - 2026-12-26 (modern edition)

### Fixed

- Packages built with sparse, short or compact resource entries show their name and icon. These forms were read wrongly.
- Languages with a three-letter code and regions with a number, such as Filipino and Latin American Spanish, are
  recognized when an app name is chosen by language.
- Vector icons are drawn correctly on systems that write decimals with a comma, and sizes such as 1.5dp keep their
  fraction.

### Changed

- The readers of binary XML and of the resource table share one bounds-checked chunk reader, in about half the code.

## [5.4.5] - 2026-12-26 (modern edition)

### Fixed

- The Diagnostics page says "from the package" only for the handlers the package really provides. The icon and the info
  tip were always shown that way, even when they were not registered.

### Changed

- The handler ids and the lists of package types are each written once, and tests compare the manifest and the scripts
  with them.

## [5.4.4] - 2026-12-26 (modern edition)

### Fixed

- Adaptive icons of `.aab` files look like those of `.apk` files: the layers are no longer drawn too small, and an icon
  with only one layer is shown.
- Shapes with a gradient, a size in dp or no declared type are drawn. They used to fail, which lost the icon.
- One unreadable color no longer makes a vector icon lose its outlines and transparency.

### Changed

- `.apk` and `.aab` icons are drawn by one class instead of two copies, and the second vector renderer is gone.

## [5.4.3] - 2026-12-26 (modern edition)

### Changed

- Plist files of iOS apps and WebP icons are read by small readers of our own. They replace two vendored libraries of
  3,200 lines, and give the same results on valid files (ADR-026).
- The table of Android attribute names takes 197 lines instead of 976.

## [5.4.2] - 2026-12-26 (modern edition)

### Changed

- The projects moved to `src/`, the vendored code to `third_party/`, and the tests of the readers to one project.
  Nothing changes for users.

## [5.4.1] - 2026-12-26 (modern edition)

### Fixed

- The small icons in the context menu (Rename, Copy information, the stores) are shown again. They were missing from
  every 5.x release.

### Changed

- The 4.x edition has its own branch, `maintenance/4.x`, and gets fixes only. This branch holds 5.x.

### Removed

- The 4.x DLL project, its window, scripts, tests and CI jobs, and 64 texts that only its window showed (in 20 languages).

## [5.4.0] - 2026-12-26 (modern edition)

### Added

- **Install** in the update bar downloads the new version, compares it with the hash that GitHub publishes, installs it
  and opens the app again. When something goes wrong the previous version comes back, and the app says why.
- The Devices page shows the real icons of the apps on the phone. They stay on this PC, so the next time is quicker.

### Changed

- The names on the Devices page appear sooner: one adb call reads several apps, packed by the phone when it can.
- Explorer reads a package once for both icon sizes, and the preview pane reads it once for the icon and the text.
- `install.ps1` unpacks the new version before it removes the old one, and puts the old one back if Windows refuses it.
- The privacy policy and the terms describe the update download and the kept icons.

### Fixed

- Icons stored under a wrong or shortened name, such as a PNG called `.webp`, are drawn. Resource shrinkers make these.
- A temporary file that could not be deleted no longer hides the result of an install or a save on the Devices page.

## [5.3.3] - 2026-12-25 (modern edition)

### Changed

- The documentation starts from one index, `docs/README.md`. The 4.x guide moved to `docs/legacy/`, and the pages
  match the current program again.
- The pictures of the app show the current look.
- The tests write to a scratch error log, so a test run no longer fills the log on the Diagnostics page.

### Removed

- Code that nothing used, 15 interface strings that no part of the program showed (in 20 languages),
  three files of the SVG library that were never compiled, and two old scripts from the 4.x guide.

## [5.3.2] - 2026-12-25 (modern edition)

### Fixed

- Screen readers now read the name of the "Back to About" link on the legal pages.

### Changed

- Every pull request now also compares the JIT and NativeAOT output of the readers and fuzzes them.
  The fuzzer also makes files whose parts refer to each other many times.
- Code scanning covers the whole solution, not only the 4.x library.
- The tests use a scratch registry key, so a test run no longer touches the settings of the installed app.

## [5.3.1] - 2026-12-25 (modern edition)

### Fixed

- Damaged `.apk`, `.aab`, `.ipa` and `.hap` files could keep the readers busy for a long time or use a lot of memory.
  The work for one file is now limited.
- Icons could fail when File Explorer asked for the same one several times at once.
- The icon and info tip handlers now cover `.msix` and `.msixbundle`.
- Apps from Google Play were marked "Suspicious" because of the data block that Google Play adds.

## [5.3.0] - 2026-12-25 (modern edition)

### Added

- **Privacy Policy** and **Terms of Service** pages in English, Arabic and French. Open them from **About**. They are
  also on the project site, in English and Arabic.

### Changed

- Only one ApkShell window opens. Starting the app again, or opening a package from File Explorer while it runs,
  shows the open window, and shows the package in it.
- The Arabic interface uses the digits 0 to 9 everywhere.

## [5.2.0] - 2026-12-25 (modern edition)

### Added

- **Devices** lists the apps installed on the connected device, with a search box and a choice between your apps and
  the system apps. The three-dot menu next to an app opens it, shows its details, saves it to the PC (`.apk`, or
  `.apks` for an app with splits), copies its package name, opens its Google Play page or its settings on the device,
  stops it, clears its data or uninstalls it. Clearing data and uninstalling ask first.
- The app remembers its window size. The first start uses a new default size, 1015 x 608 at 100% scale.
- The log in **Diagnostics** has a colour for each level, a filter, a search box, and buttons to copy or clear it.

### Changed

- A new look with colours that follow the logo, in the light and dark themes. High contrast keeps the system colours.
- The app uses the open source font Readex Pro from Google Fonts for Arabic and Latin text. It ships with the app.
- The device list on **Devices** is smaller and shows the model name instead of the raw `adb` line.
- **Settings** is grouped by subject: general, File Explorer, icons, text patterns, store links and tools.
- **About** and the other pages use the same cards and headings.

### Fixed

- **Diagnostics** showed the preview pane and the context menu as not registered although the package provides them.

## [5.1.6] - 2026-12-25 (modern edition)

### Changed

- The logs moved from the shared folder `C:\Users\Public` to `%LOCALAPPDATA%\ApkShell\Logs`, which other users cannot
  read. The app deletes the old shared log (ADR-023).
- **Microsoft Store** searches the store for the app's name. The old address no longer exists.
- An error the app does not expect is logged and shown at the top of the window. It no longer closes the app.

### Fixed

- A terminal window opened every time you went to the **Devices** page, and during install and uninstall there.
- `.msix` and `.msixbundle` files had a generic icon, no tooltip and no menu.
- An `.ipa` with an App Store id above 2147483647 failed or linked to the wrong app. An `.ipa` with a watch app could
  show the watch app's details.
- `.aab` files now show the app's own icon.
- A damaged package had no menu at all. The commands that do not need its contents now stay available.
- Store links on a mixed selection stopped at the first file of another type.
- JPEG, GIF and TIFF icons that declare a huge size are refused before they are decoded, as PNG icons already were.
- Large split packages need less memory, and looking up files inside a package is faster.
- 4.x: the settings window showed several options as off while they were on.

## [5.1.5] - 2026-12-25 (modern edition)

### Changed

- Thumbnails are on by default, as the app's Settings page already showed. Turn them off there with **Thumbnails**.

### Fixed

- The Settings page showed `.appx` icons, the file type badge, adaptive icons and the APKMirror link as on while they
  were off. It now shows the real defaults, and turning adaptive icons on refreshes the cached icons.
- A damaged package stayed locked for a while after a failed read, so it could not be deleted or replaced.
- A malformed `.hap` could keep the reading process busy.
- CSV export writes a cell that starts with `=`, `+`, `-` or `@` as text, so a spreadsheet does not run it.

## [5.1.4] - 2026-12-25 (modern edition)

### Fixed

- Columns and thumbnails were missing for `.appx`, `.msix`, `.appxbundle` and `.msixbundle` when another app, such as
  App Installer, is the default for them. Both options in Settings now also register the handlers for your account (ADR-022).
  If they are already on, open the app once after the update.
- The per-user option did not register the `.hap` icon and tooltip outside the app's private registry view.
- `install.ps1` stopped after removing the old version when Explorer still had the shell DLL loaded.

## [5.1.3] - 2026-12-25 (modern edition)

### Security

- Malformed Android packages could make File Explorer stop responding or restart. The readers now limit how much
  work one file can cause, for `.apk`, `.aab`, `.xapk`, `.apks` and `.apkm`.

## [5.1.2] - 2026-12-25 (modern edition)

### Fixed

- **Copy info** and **Search in Stores** opened blank in the Windows 11 context menu, and with a white frame in the
  classic one. Explorer supports one submenu level for packaged commands, so their entries are now listed
  directly under **APK Shell Extension**.

## [5.1.1] - 2026-12-25 (modern edition)

### Fixed

- Explorer columns stayed empty after installing the package, because Windows reads property handlers from a
  machine-wide list only. **App name, version and publisher columns** in Settings now adds the entries, with
  administrator approval (ADR-021).

## [5.1.0] - 2026-12-25 (modern edition)

### Added

- HarmonyOS `.hap` packages: name, package, version, SDK levels, permissions and icon,
  for both the stage model (`module.json`) and the FA model (`config.json`).
- Thumbnails for `.ipa`, `.appx`, `.appxbundle` and `.hap`; the package type comes from the zip layout.
- Explorer columns: app name (Title), package id (Subject), version (File version and Product version)
  and publisher (Company), sortable and shown in the details pane. Read-only property handler.
- Permissions in the app inspector and `apkshellext info --permissions`, with dangerous and special
  permissions marked.
- Compare two packages: a Compare page in the app and `apkshellext compare`.
- Drop a package on a device card on the Devices page to install it on that device.
- Update check against the latest GitHub release, once a day, with a setting to turn it off.
- Issue forms for bug reports and feature requests.
- ARM64 builds: `eng/build-package.ps1 -Platform ARM64` makes an ARM64 MSIX, with libwebp 1.6.0
  cross-built for ARM64 (`build/libwebp/build-libwebp.ps1 -MsvcArm64`).

### Changed

- Settings from the old `HKCU\Software\ApkShellext2` key are copied to `HKCU\Software\ApkShell`
  the first time the app or the CLI starts. Values already set under the new key are kept.

## [5.0.0] - 2026-12-20 (modern edition)

The modern edition rebuilds ApkShell on .NET 10 for Windows 11 x64.
See [docs/README.md](docs/README.md).

### Added

- Windows 11 top-level context menu (`IExplorerCommand`), declared by the MSIX package.
- Preview pane handler: icon, name and package facts, mirrored for right-to-left languages.
- WinUI 3 desktop app: package inspector, ADB devices, LAN sharing with a QR code, settings, diagnostics.
  English, Arabic and French.
- `apkshellext` command line tool: `info`, `icon`, `csv`, `xml`, `rename`, `adb`, `share`, `repair`.
  ADB install and uninstall, including split bundles.
- MSIX packaging. The package declares the thumbnail handler, the preview handler and the Windows 11 menu.
- App option **Icons and tooltips in every Explorer view**: registers the icon and info tip handlers
  for the current user, because an MSIX package cannot declare them.
- Optional mask for Android adaptive icons: circle, rounded square or squircle.
- Desktop MSIX packages read their largest logo. WebP icons stored under a `.png` name decode.
- `.aab` files in the protobuf (aapt2) format are read.
- IPA: `iTunesArtwork` is used when the plist icon is small.
- Tests: JIT/NativeAOT parity check, mutation fuzzing of the NativeAOT readers, a harness that loads the
  shell DLL the way Explorer does, and Windows Sandbox scripts.
- Local checks with lefthook (`lefthook.yml`): rule tests before each commit, build and all tests before each push.
- CI job for the modern edition (kept off for now).
- Repository rules: English-only files, one-line comments of at most 100 characters.
  `LanguageRuleTests` and `CommentRuleTests` enforce them. See [CONTRIBUTING.md](CONTRIBUTING.md).
- Documentation: architecture, building, installing, CLI, testing and decision records under [docs/](docs/).
  Arabic README ([README.ar.md](README.ar.md)).

### Changed

- The project is renamed from ApkShellext2 to ApkShell: projects, namespaces, the MSIX identity and the
  settings key `HKCU\Software\ApkShell`. Settings saved under the old key are not carried over.
- The shell DLL is built with NativeAOT: no .NET Framework, no regasm, faster first load.
  Explorer no longer loads a CLR. See ADR-004 in [docs/decisions/README.md](docs/decisions/README.md).
- Windows 11 x64 only (build 22000 or later).
- Icon cache keys include the drawing settings, so a new adaptive icon shape shows at once.
- Commands that need a window (CSV export, XML extraction, preferences) moved from the Explorer menu
  to the app and the CLI.
- Large source files were split into smaller files along their types.
- The changelog moved from the README to this file. Third-party licenses moved to
  [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

### Removed

- The update check. The DLL never uses the network.
- Chinese documentation and Chinese text in source files. The user interface translations stay.
- Unused code, resources and designer files.

### Security

- The vector drawable renderer is hardened against hostile input.
- Parsers are fuzzed in their NativeAOT build.

## 4.2.0 and earlier

The entries and detailed notes of 3.x and 4.x are in the tag [`v5.4.0`](https://github.com/hamzamg/apkshell/blob/v5.4.0/CHANGELOG.md).

[6.1.2]: https://github.com/hamzamg/apkshell/releases/tag/v6.1.2
[6.1.0]: https://github.com/hamzamg/apkshell/releases/tag/v6.1.0
[6.0.0]: https://github.com/hamzamg/apkshell/releases/tag/v6.0.0
[5.4.8]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.8
[5.4.7]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.7
[5.4.6]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.6
[5.4.5]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.5
[5.4.4]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.4
[5.4.3]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.3
[5.4.2]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.2
[5.4.1]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.1
[5.4.0]: https://github.com/hamzamg/apkshell/releases/tag/v5.4.0
[5.3.3]: https://github.com/hamzamg/apkshell/releases/tag/v5.3.3
[5.3.2]: https://github.com/hamzamg/apkshell/releases/tag/v5.3.2
[5.3.1]: https://github.com/hamzamg/apkshell/releases/tag/v5.3.1
[5.3.0]: https://github.com/hamzamg/apkshell/releases/tag/v5.3.0
[5.2.0]: https://github.com/hamzamg/apkshell/releases/tag/v5.2.0
[5.1.6]: https://github.com/hamzamg/apkshell/releases/tag/v5.1.6
[5.1.5]: https://github.com/hamzamg/apkshell/releases/tag/v5.1.5
[5.1.4]: https://github.com/hamzamg/apkshell/releases/tag/v5.1.4
[5.1.3]: https://github.com/hamzamg/apkshell/releases/tag/v5.1.3
[5.1.1]: https://github.com/hamzamg/apkshell/releases/tag/v5.1.1
[5.1.0]: https://github.com/hamzamg/apkshell/releases/tag/v5.1.0
[5.0.0]: https://github.com/hamzamg/apkshell/releases/tag/v5.0.0
