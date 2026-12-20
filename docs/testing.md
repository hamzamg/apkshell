# Testing

Every test project must keep passing. Build requirements are in [building.md](building.md).

## Overview

| What | Project | Command |
|------|---------|---------|
| Parsers and shared code on .NET 10, plus the inherited tests | `tests/ApkShellext2.Core.Tests` | `dotnet test tests\ApkShellext2.Core.Tests` |
| Command line tool | `tests/ApkShellext2.Cli.Tests` | `dotnet test tests\ApkShellext2.Cli.Tests` |
| Inherited .NET Framework 4.8 suite | `tests/ApkShellext2.Tests` | `dotnet test tests\ApkShellext2.Tests -p:SignAssembly=false` |
| JIT and NativeAOT give the same output | `tests/ApkShellext2.Core.AotSmoke` | `tests\ApkShellext2.Core.AotSmoke\run-parity.ps1` |
| Mutation fuzzing of the readers (NativeAOT) | `tests/ApkShellext2.Fuzz` | `tests\ApkShellext2.Fuzz\run-fuzz.ps1` |
| Load the shell DLL the way Explorer does | `tests/ApkShellext2.Native.Harness` | see [below](#native-harness) |
| Register and check in Explorer | `eng/native/*.ps1` | see [Windows Sandbox](#windows-sandbox) |

`ApkShellext2.Tests` and `ApkShellext2.Fuzz` are not in `ApkShellext2.sln`; run them by path.
Python 3 is needed by `run-parity.ps1` and `new-sandbox.ps1`: they generate the sample packages.

## Unit tests

### ApkShellext2.Core.Tests (NUnit 5, net10)

Tests for the modern code: AAB protobuf reader, adaptive icon mask, APPX logos, icon cache key, IPA artwork,
per-user handlers, preview renderer, shell menu, WebP under a `.png` name and the package version.
It also compiles the inherited tests from `tests/ApkShellext2.Tests` by link, except the tests of the 4.x
shell and registration layer, so the parsers are checked on .NET 10 too.

Two tests enforce the repository rules from [CONTRIBUTING.md](../CONTRIBUTING.md):

| Test | Rule |
|------|------|
| `LanguageRuleTests` | No Chinese, Japanese or full-width characters in text files. UI translations, test data and vendored third-party folders are skipped. |
| `CommentRuleTests` | Comments in new code are English, one line, at most 100 characters, with no separator lines. It covers the modern projects and a list of rewritten files. |

### ApkShellext2.Cli.Tests (NUnit 5, net10)

ADB argument planning (`AdbPlanTests`), the share server (`ShareTests`) and the cache file filter and
registration state of `repair` (`RepairTests`).

### ApkShellext2.Tests (NUnit 3, net48)

The suite of the 4.x edition: readers, parsers, archive guards, CSV, verdicts, translations, the shell layer
and registration. It runs on Windows only.

## AOT parity

```powershell
tests\ApkShellext2.Core.AotSmoke\run-parity.ps1
```

The script generates sample packages from the test fixtures, runs the readers once under JIT and once as a
NativeAOT executable, and prints every reader field and a hash of the 256 px icon.
It fails if JIT and AOT differ, or if the output differs from `golden.txt`.
Update `golden.txt` only on purpose, after reviewing the change.

## Fuzzing

```powershell
tests\ApkShellext2.Fuzz\run-fuzz.ps1 [-Seconds 60] [-Rounds 5] [-Seed 1]
```

The fuzzer is a NativeAOT build. It mutates the samples (`png-icon.apk`, `webp-icon.apk`, `sample.aab`,
`sample.ipa`, `sample.appx`) and reads each result the way Explorer would.
A round fails on a crash, on a read slower than 2 seconds, or on a file left open.
Inputs that fail are copied to `tests\ApkShellext2.Fuzz\work\findings`.
The script prints `FUZZ PASS` when every round passed.

## Native harness

```powershell
dotnet publish tests\ApkShellext2.Native.Harness -c Release -o tests\ApkShellext2.Native.Harness\out
tests\ApkShellext2.Native.Harness\out\ApkShellext2.Native.Harness.exe <dll> <iterations> <file>...
```

The harness is itself a NativeAOT executable, so it has no CLR, like Explorer. Without registering anything it:

- loads the DLL with `LoadLibrary` and calls `DllGetClassObject`;
- checks that `coreclr.dll` is not loaded and that the DLL imports no network module;
- calls the icon, thumbnail, info tip, preview, classic menu and Windows 11 menu handlers on each file;
- checks that each file is not locked after the call;
- prints memory, handle and GDI object counts before and after the run, to spot leaks.

Exit code 0 means every check passed.
`harness --shell <file>...` asks the shell itself for icons and thumbnails. It is used after registration in
Windows Sandbox.

## Windows Sandbox

Explorer registration is tested in Windows Sandbox only, never on the development machine (ADR-009).
Windows Sandbox must be turned on in Windows features.

```powershell
.\eng\build-package.ps1        # optional: include the MSIX test
.\eng\native\new-sandbox.ps1
```

`new-sandbox.ps1` publishes the DLL and the harness, generates samples, copies the scripts and writes a `.wsb`
file into a new folder under `artifacts\sandbox-runs\<time>`. Open that `.wsb` file to start the Sandbox.
Networking and the clipboard are off, and the staged folder is mapped read-only.

Inside the Sandbox, `run-in-sandbox.ps1` runs by itself:

1. Calls the DLL directly through the harness.
2. Registers it per user with `register.ps1`, checks icons through the shell, unregisters with `unregister.ps1`
   and checks again.
3. Repeats with a machine-wide registration (`HKLM`), because the Sandbox runs elevated with UAC off and COM
   then ignores per-user classes.
4. If an MSIX was staged, installs the package and checks the thumbnail and the Windows 11 menu verbs.

Results are written to the mapped results folder and to `ApkShellext2-result.txt` on the Sandbox desktop.

`register.ps1 -DllPath <dll>` refuses to run outside Windows Sandbox unless `-AllowOutsideSandbox` is passed.
`unregister.ps1` removes only keys that carry its owner value.
`eng\native\test-scripts.ps1` runs both scripts against a scratch registry root and checks that nothing is left.

## Local checks (lefthook)

GitHub Actions is off for this repository. Checks run on your machine through [lefthook](https://lefthook.dev),
configured in `lefthook.yml`.

```powershell
winget install evilmartians.lefthook
lefthook install
```

| Hook | Runs |
|------|------|
| `pre-commit` | `CommentRuleTests` and `LanguageRuleTests`, when `.cs`, `.md` or `.xaml` files are staged |
| `pre-push` | `eng\build-solution.ps1`, then Core.Tests, Cli.Tests and the net48 suite; stops at the first failure |

Run a hook by hand with `lefthook run pre-push`. Skip one in an emergency with `LEFTHOOK=0 git push`.

## Continuous integration

The workflows are in `.github/workflows/` (`ci.yml` has a job for each edition). They are kept for when
Actions is turned on again; until then lefthook is the gate.
