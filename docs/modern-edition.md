# ApkShell modern edition (.NET 10, Windows 11)

The modern edition (5.0) rebuilds ApkShell on .NET 10. It keeps the parsers and the behavior of the 4.x
line and adds a desktop app and a command line tool. It runs on Windows 11 x64 only (build 22000 or later).

| Component | Folder | What it is |
|-----------|--------|------------|
| Shell DLL | `ApkShell.Native` | NativeAOT COM server loaded by Explorer. It never uses the network. |
| App | `ApkShell.App` | WinUI 3 app packaged as MSIX. English, Arabic and French. |
| CLI | `ApkShell.Cli` | `apkshellext.exe` |
| Core | `ApkShell.Core` | Code shared by the three. |

## Documentation

| Page | Content |
|------|---------|
| [architecture.md](architecture.md) | Projects, layering, hosting model, COM handlers and CLSIDs, registration, settings |
| [building.md](building.md) | Requirements, MSIX package, DLL and CLI builds |
| [installing.md](installing.md) | Install for testing, the per-user icons option, repair, 4.x scripts |
| [cli.md](cli.md) | Every `apkshellext` command and option |
| [testing.md](testing.md) | Unit tests, AOT parity, fuzzing, native harness, Windows Sandbox |
| [legal.md](legal.md) | Privacy Policy and Terms of Service: where the texts are and how to change them |
| [decisions/README.md](decisions/README.md) | Architecture decision records |
| [decisions/hosting-spike.md](decisions/hosting-spike.md) | Measurements behind the NativeAOT choice |

## Tests

Summary of the test commands. Details are in [testing.md](testing.md).

| What | Command |
|------|---------|
| Parsers and shared code on .NET 10 | `dotnet test tests\ApkShell.Core.Tests` |
| Command line tool | `dotnet test tests\ApkShell.Cli.Tests` |
| Inherited .NET Framework 4.8 suite | `dotnet test tests\ApkShell.Tests -p:SignAssembly=false` |
| JIT and NativeAOT give the same output | `tests\ApkShell.Core.AotSmoke\run-parity.ps1` |
| Mutation fuzzing of the readers | `tests\ApkShell.Fuzz\run-fuzz.ps1` |
| Load the shell DLL without registering it | `tests\ApkShell.Native.Harness` |

## Install for testing

Turn on Developer Mode, build the package, then install it:

```powershell
.\eng\build-package.ps1
.\eng\dev-install.ps1 -WithShellHandlers
```

Remove it with `.\eng\dev-install.ps1 -Uninstall`. Details are in [installing.md](installing.md).

## Third-party components

See [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## Changes from 4.2.0

See the 5.0.0 section of [CHANGELOG.md](../CHANGELOG.md).
