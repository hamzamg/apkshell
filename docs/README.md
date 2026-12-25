# ApkShell documentation

ApkShell has two editions in this repository. New work goes into the modern edition.

| Edition | Runs on | Status |
|---------|---------|--------|
| Modern (5.x) | Windows 11 build 22000 or later, x64 or ARM64, .NET 10 | Current |
| 4.x | Windows 10 and 11, .NET Framework 4.8 | Legacy |

## Use

| Page | Content |
|------|---------|
| [installing.md](installing.md) | Install, remove and repair both editions |
| [cli.md](cli.md) | Every `apkshellext` command and option |

## Develop the modern edition

| Page | Content |
|------|---------|
| [architecture.md](architecture.md) | Projects, layering, hosting model, COM handlers, registration, settings |
| [building.md](building.md) | Requirements, MSIX package, DLL and CLI builds |
| [testing.md](testing.md) | Unit tests, AOT parity, fuzzing, native harness, Windows Sandbox, CI |
| [decisions/README.md](decisions/README.md) | Architecture decision records |
| [decisions/hosting-spike.md](decisions/hosting-spike.md) | Measurements behind the NativeAOT choice |

## Maintain the 4.x edition

| Page | Content |
|------|---------|
| [legacy/building.md](legacy/building.md) | Build, test, package and release |
| [legacy/architecture.md](legacy/architecture.md) | Source layout, COM interop, registration, context menu |
| [../build/libwebp/README.md](../build/libwebp/README.md) | Rebuild the native libwebp DLLs (used by both editions) |

## Repository pages

| Page | Content |
|------|---------|
| [../CHANGELOG.md](../CHANGELOG.md) | Release history; detailed 3.6 to 4.2 notes are in [../release-notes/](../release-notes/) |
| [../CONTRIBUTING.md](../CONTRIBUTING.md) | Language, comment and pull request rules |
| [../SECURITY.md](../SECURITY.md) | How to report a vulnerability |
| [../THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) | Third-party components and licenses |
