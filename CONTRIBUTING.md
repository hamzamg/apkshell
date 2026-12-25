# Contributing

## Language and comment rules

These rules apply to every file in the repository. Tests enforce them.

- **English only.** Code, identifiers, comments, commit messages, documentation and scripts are written in English. The only exceptions are UI translations (`*.resx`, `*.resw`), test data that checks those translations or non-ASCII handling, and the Arabic README (`README.ar.md`). No Chinese text anywhere else (`LanguageRuleTests`).
- **Comments are one line of at most 100 characters.** No multi-line comment blocks, no `/* */` blocks, no separator lines such as `// ----`. If an explanation needs more, it belongs in `docs/` (`CommentRuleTests` checks every first-party `.cs` file; third-party folders and generated `*.Designer.cs` files are exempt).
- Third-party code under `third_party/SVG`, `third_party/WebP-wrapper`, `third_party/PlistCS` and the `PNGDecrush` submodule keeps its upstream form.

## Before opening a pull request

- Changes to 4.x go to the [`maintenance/4.x`](https://github.com/hamzamg/apkshell/tree/maintenance/4.x) branch.
- Run `dotnet build ApkShell.sln -c Release -p:Platform=x64` and the tests listed in [docs/testing.md](docs/testing.md).
- User-visible changes get a line under *Unreleased* in [CHANGELOG.md](CHANGELOG.md).
- README.md and README.ar.md change together.
- A file move goes in its own commit, with no logic change, so `git blame` keeps the history.

## Local checks

Install [lefthook](https://lefthook.dev) and run `lefthook install` once. It runs the rule tests before each commit
and the build and all tests before each push. See [docs/testing.md](docs/testing.md#local-checks-lefthook).
