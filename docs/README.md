# ApkShell documentation

These pages cover 6.x. Support for the 4.x edition ended with 6.1.1.

| Edition | Runs on | Status |
|---------|---------|--------|
| Modern (6.x) | Windows 11 build 22000 or later, x64 or ARM64, .NET 10 | Current |
| 4.x | Windows 10 and 11, .NET Framework 4.8 | No longer supported; its guide is in the tag [`v5.4.0`](https://github.com/hamzamg/apkshell/tree/v5.4.0/docs/legacy) |

## Use

| Page | Content |
|------|---------|
| [installing.md](installing.md) | Install, remove and repair |
| [cli.md](cli.md) | Every `apkshellext` command and option |

## Develop

| Page | Content |
|------|---------|
| [architecture.md](architecture.md) | Projects, layering, hosting model, COM handlers, registration, settings |
| [building.md](building.md) | Requirements, MSIX package, DLL and CLI builds |
| [testing.md](testing.md) | Unit tests, AOT parity, fuzzing, native harness, Windows Sandbox, CI |
| [../third_party/libwebp/README.md](../third_party/libwebp/README.md) | Rebuild the native libwebp DLLs |
| [decisions/README.md](decisions/README.md) | Architecture decision records |
| [decisions/hosting-spike.md](decisions/hosting-spike.md) | Measurements behind the NativeAOT choice |

## Repository pages

| Page | Content |
|------|---------|
| [../CHANGELOG.md](../CHANGELOG.md) | Release history; detailed 3.6 to 4.2 notes are in [../release-notes/](../release-notes/) |
| [../CONTRIBUTING.md](../CONTRIBUTING.md) | Language, comment and pull request rules |
| [../SECURITY.md](../SECURITY.md) | How to report a vulnerability |
| [../THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) | Third-party components and licenses |
