<!-- 中英文皆可。Descriptions in English or Chinese are both fine. -->

- [ ] `msbuild ApkShellext2\ApkShellext2.csproj -p:Configuration=Release` builds with **zero warnings** (the project keeps a zero-warning baseline, see compile_guidance.md §5.3)
- [ ] If the change touches the modern edition: `dotnet build ApkShellext2.sln -c Release -p:Platform=x64` and the tests listed in docs/modern-edition.md pass
- [ ] Manually tested in Explorer (state Windows version; for icon changes attach before/after screenshots)
- [ ] User-visible strings added to all satellite resources, or explicitly marked as English-only
- [ ] Added a line to the changelog table in README.md / README.zh-CN.md, or to `release-notes/`, if user-visible
