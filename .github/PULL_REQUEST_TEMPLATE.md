<!-- Write the description in English. -->

- [ ] `msbuild ApkShell\ApkShell.csproj -p:Configuration=Release` builds with **zero warnings** (the project keeps a zero-warning baseline, see docs/legacy/building.md §5.3)
- [ ] If the change touches the modern edition: `dotnet build ApkShell.sln -c Release -p:Platform=x64` and the tests listed in docs/testing.md pass
- [ ] Manually tested in Explorer (state Windows version; for icon changes attach before/after screenshots)
- [ ] User-visible strings added to all satellite resources, or explicitly marked as English-only
- [ ] Added a line under *Unreleased* in CHANGELOG.md, if user-visible
