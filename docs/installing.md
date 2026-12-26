# Installing

## Modern edition (6.x)

The latest version is on the [Releases page](https://github.com/hamzamg/apkshell/releases/latest). The package is not signed yet, so it installs through Developer Mode:
extract the `ApkShell` zip for x64 or ARM64 and run `.\install.ps1 -WithShellHandlers` (`eng/install-release.ps1`).
The steps below install a local build instead. Build it first: see [building.md](building.md).

### Install for testing

1. Turn on **Developer Mode** in Windows Settings.
2. Build the package: `.\eng\build-package.ps1`.
3. Install it:

```powershell
.\eng\dev-install.ps1                    # the app only, without Explorer handlers
.\eng\dev-install.ps1 -WithShellHandlers # the app and its Explorer handlers
```

`dev-install.ps1` takes the newest `.msix` in `artifacts\msix`, unpacks it to `artifacts\dev-install` and
registers that folder with `Add-AppxPackage -Register`. No certificate is needed.
Without `-WithShellHandlers`, the script removes the `Extensions` from the manifest first, so Explorer is not
touched. An installed copy is always removed before the new one is registered.

### Update

When a newer version exists, the app shows a bar with **Install**. It downloads the package for your PC from the
releases of this project, compares its size and SHA-256 with what GitHub publishes, and starts the `install.ps1`
inside it without a window. Windows closes the app while the package is replaced; the script then opens it again.

The script unpacks the new version first and keeps a copy of the old one. If Windows refuses the new version, the old
one is registered again and the app shows the reason. The shell handlers stay on if they were on.
A copy that runs without a package shows **Download** instead, which opens the releases page.

### Remove

```powershell
.\eng\dev-install.ps1 -Uninstall
```

This removes the package and the `artifacts\dev-install` folder.
If you turned on the per-user option below, turn it off in the app first.

### Icons and tooltips in every view

The package registers the thumbnail, the preview pane and the Windows 11 menu.
It cannot register the per-file icon handler or the info tip handler.

In the app, open **Settings** and turn on **Icons and tooltips in every Explorer view**.
The app asks first, then writes the icon, info tip and thumbnail handlers to `HKCU\Software\Classes` for your account only.
Turning the option off removes only the keys the app wrote.

| Without the option | With the option |
|--------------------|-----------------|
| Real icon for `.apk`, `.ipa`, `.appx`, `.msix`, their bundles and `.hap`, from the Medium icons view up (thumbnail) | Real icon for all types in every view |
| Generic icon in Details and List views | Real icon in Details and List views |
| No info tip | Info tip on hover |
| Thumbnails only for types whose default app is ApkShell | Thumbnails whatever the default app is |

See [architecture.md](architecture.md#per-user-option-adr-020) for the keys.

### Explorer columns

The app name, version and publisher columns need one entry per file type under
`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\PropertySystem\PropertyHandlers`. A package cannot write there.

In the app, open **Settings** and turn on **App name, version and publisher columns in Explorer**, then approve the
administrator prompt. The app never replaces a handler that another program registered. It also registers the column
class under `HKCU\Software\Classes\CLSID`, so the columns work when another app opens the file type.
In File Explorer, use the Details view, right-click a column header, choose **More** and add Title, Subject,
Company or File version. Turn the option off before you uninstall the app.

### Repair

```powershell
apkshellext repair                 # shows the per-user registration of each handler
apkshellext repair --clear-caches  # restarts Explorer and deletes its icon and thumbnail caches
```

`repair` reads `HKCU\Software\Classes\CLSID\{clsid}\InprocServer32` for each handler and prints
`registered`, `not registered` or `broken: missing <path>`. Handlers declared by the package do not appear
there. The app's **Diagnostics** page shows the registration state, including the package's handlers, and the log,
which is kept in `%LOCALAPPDATA%\ApkShell\Logs`.
See [cli.md](cli.md#repair).

### Known limitations

- The ARM64 package is cross-built and has not been run on an ARM64 device yet.
- Not tested yet: release signing, and drag and drop into the app.
- Windows Sandbox runs elevated with UAC off, so COM ignores HKCU classes there. The per-user option cannot be
  checked in Sandbox.

## 4.x edition

Support for 4.x ended with 6.1.1. Its scripts and guide, with the steps to remove it, stay in the tag
[`v5.4.0`](https://github.com/hamzamg/apkshell/blob/v5.4.0/docs/installing.md#4x-edition).
