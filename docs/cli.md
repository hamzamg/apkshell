# `apkshellext` command line tool

`apkshellext.exe` is part of the modern edition. It is built with NativeAOT from `ApkShell.Cli`.
Build it with `dotnet publish src\ApkShell.Cli -c Release -o src\ApkShell.Cli\out`.

Every command prints its own help with `--help`, for example `apkshellext adb install --help`.
Output is UTF-8.

## Commands

| Command | What it does |
|---------|--------------|
| [`info`](#info) | Shows what each package says about itself |
| [`compare`](#compare) | Shows what changed between two packages |
| [`icon`](#icon) | Saves the package icon as PNG |
| [`csv`](#csv) | Writes one CSV row per package |
| [`xml`](#xml) | Decodes a binary XML entry of an APK |
| [`rename`](#rename) | Renames packages with the rename pattern from the settings |
| [`adb`](#adb) | Installs, removes and copies apps through adb |
| [`share`](#share) | Shares a file to a phone on the same network through a QR code |
| [`repair`](#repair) | Shows the Explorer registration and can rebuild Explorer's caches |

The package commands (`info`, `compare`, `icon`, `csv`, `xml`, `rename`) only read files. They never use the network.

## info

```
apkshellext info <files>... [--json] [--permissions]
```

| Argument / option | Meaning |
|-------------------|---------|
| `files` | One or more package files |
| `--json` | Write a JSON array instead of text |
| `--permissions`, `-p` | Also list the requested permissions, each rated `dangerous`, `special` or `normal` |

Fields: `file`, `type`, `name`, `package`, `version`, `revision`, `publisher`, `minSdk`, `targetSdk`,
`debuggable`, `packer`, `icon`. Empty fields are left out, except `name`.
With `--permissions`, JSON adds `permissions`: an array of `{ "name", "risk" }`, riskiest first.
Android packages read `uses-permission` from the manifest; `.hap` files read `requestPermissions`.
A file that cannot be read gets `file` and `error`. Exit code 1 if any file failed.

## compare

```
apkshellext compare <old> <new> [--json] [--all]
```

| Argument / option | Meaning |
|-------------------|---------|
| `old`, `new` | The two package files |
| `--json` | Write a JSON object instead of text |
| `--all` | Also show the facts that are the same |

Text output marks each changed fact with `*` as `old -> new`, then lists the permissions
the new package added and removed. It warns when the package names differ.
JSON fields: `samePackage`, `facts` (`key`, `old`, `new`, `same`), `added`, `removed`.
Exit code 1 if either file cannot be read.

## icon

```
apkshellext icon <file> --output <png> [--size <pixels>]
```

| Argument / option | Meaning |
|-------------------|---------|
| `file` | Package file |
| `--output`, `-o` | PNG to write (required) |
| `--size` | Edge length in pixels, 16 to 1024, default 256 |

Exit code 1 if the package has no readable icon, 2 if `--size` is out of range.

## csv

```
apkshellext csv <files>... --output <csv>
```

| Argument / option | Meaning |
|-------------------|---------|
| `files` | One or more package files |
| `--output`, `-o` | CSV to write (required) |

Uses the same writer as the 4.x **Export** command: one row per file, also for unreadable files.
A cell that starts with `=`, `+`, `-` or `@` gets a leading `'`, so a spreadsheet shows it as text.
Prints the row and error counts to standard error. Exit code 1 if any file failed.

## xml

```
apkshellext xml <file> [--entry <name>] [--output <xml>]
```

| Argument / option | Meaning |
|-------------------|---------|
| `file` | APK file |
| `--entry` | Binary XML entry inside the APK, default `AndroidManifest.xml` |
| `--output`, `-o` | XML to write; standard output when left out |

Exit code 2 if the file is not an APK.

## rename

```
apkshellext rename <files>... [--dry-run]
```

| Argument / option | Meaning |
|-------------------|---------|
| `files` | One or more package files |
| `--dry-run` | Print the new names without renaming |

The pattern is the `RenamePattern` setting in `HKCU\Software\ApkShell`, edited in the app.
Each line prints `old -> new`. Exit code 1 if any file failed.

## adb

```
apkshellext adb [--adb <path>] [--serial <serial>] <subcommand>
```

| Option | Meaning |
|--------|---------|
| `--adb` | Path to `adb.exe` |
| `--serial`, `-s` | Device serial from `adb devices` |

Both options also work after the subcommand.
Without `--adb`, the tool looks in `%ANDROID_HOME%\platform-tools`, `%ANDROID_SDK_ROOT%\platform-tools`,
`%LOCALAPPDATA%\Android\Sdk\platform-tools`, then `PATH`. It never downloads adb.
Exit code 3 if `adb.exe` was not found.
`adb.exe` runs with an argument list, so paths never pass through a shell.

### adb devices

```
apkshellext adb devices
```

Lists attached devices and emulators: serial, state and description.

### adb install

```
apkshellext adb install <file> [--replace] [--downgrade]
```

| Argument / option | Meaning |
|-------------------|---------|
| `file` | `.apk`, `.xapk`, `.apks` or `.apkm` |
| `--replace`, `-r` | Keep data and replace an installed app |
| `--downgrade`, `-d` | Allow a lower version code |

Split containers are extracted to a temporary folder (at most 8 GiB) and installed together.
The folder is deleted afterwards. Exit code 2 for other file types.

### adb uninstall

```
apkshellext adb uninstall <target> [--yes]
```

| Argument / option | Meaning |
|-------------------|---------|
| `target` | Package name, or a package file to read it from |
| `--yes` | Do not ask before removing the app and its data |

The package name is checked before it is passed to adb. Without `--yes`, the tool asks for `y`.
With redirected input and no `--yes`, it stops with exit code 2.

### adb pull

```
apkshellext adb pull <package> [--output <folder>]
```

| Argument / option | Meaning |
|-------------------|---------|
| `package` | Package name installed on the device |
| `--output`, `-o` | Folder for the APK files, default the current folder |

One APK is saved as `<package>.apk`. Several splits go into a `<package>` subfolder.

## share

```
apkshellext share <file> [--address <ip>] [--port <n>] [--minutes <n>] [--keep] [--png <file>] [--http]
```

| Argument / option | Meaning |
|-------------------|---------|
| `file` | File to offer, usually an APK |
| `--address` | Local IPv4 address to listen on; the best private LAN address when left out: one with a gateway first, virtual adapters last |
| `--port` | Port; a free one when 0 (default) |
| `--minutes` | Stop after this many minutes, default 10, clamped to 1 to 120 |
| `--keep` | Keep serving after the first complete download |
| `--png` | Also save the QR code as PNG |
| `--http` | Use plain http, without encryption and without a certificate warning |

The tool prints a QR code in the terminal and the link.
The server offers one file on a random 128-bit path. Any other request gets 404.
The link uses https with a self-signed certificate made for this share and valid for one day. The phone cannot check it, so
its browser shows a warning: tap **Advanced**, then **Proceed**. The same link typed with http redirects to https.
Until a device connects, the tool sends one byte to port 9 (discard) of up to 254 addresses of the local network every
15 seconds. Some networks lose the broadcast that a phone uses to find the PC; this message tells the phone where it is.
It stops after the first complete download (unless `--keep`), after the time limit, or on
Ctrl+C. Up to 16 devices are served at the same time. Windows may ask to allow `apkshellext` through the firewall.
Exit code 3 if no local network address was found.

## repair

```
apkshellext repair [--clear-caches] [--yes]
```

| Option | Meaning |
|--------|---------|
| `--clear-caches` | Restart Explorer and delete its icon and thumbnail caches |
| `--yes` | Do not ask before restarting Explorer |

Without options, `repair` prints one line per handler (`icon`, `thumbnail`, `infotip`, `preview`, `menu`) with
its per-user (HKCU) registration: `registered: <path>`, `not registered` or `broken: missing <path>`.
Handlers declared by the MSIX package are not listed there.

`--clear-caches` deletes only `thumbcache_*.db` and `iconcache_*.db` in
`%LOCALAPPDATA%\Microsoft\Windows\Explorer`, then starts Explorer again. Files still in use are counted and
left alone.
