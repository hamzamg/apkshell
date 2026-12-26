# Contributing

## Language and comment rules

These rules apply to every file in the repository. Tests enforce them.

- **English only.** Code, identifiers, comments, commit messages, documentation and scripts are written in English. The only exceptions are UI translations (`*.resx`, `*.resw`), test data that checks those translations or non-ASCII handling, and the Arabic README (`README.ar.md`). No Chinese text anywhere else (`LanguageRuleTests`).
- **Comments are one line of at most 100 characters.** No multi-line comment blocks, no `/* */` blocks, no separator lines such as `// ----`. If an explanation needs more, it belongs in `docs/` (`CommentRuleTests` checks every first-party `.cs` file; third-party folders and generated `*.Designer.cs` files are exempt).
- Third-party code under `third_party/SVG` and the `PNGDecrush` submodule keeps its upstream form.

## Before opening a pull request

- Only 6.x takes changes. Support for 4.x ended with 6.1.1.
- Run `dotnet build ApkShell.sln -c Release -p:Platform=x64` and the tests listed in [docs/testing.md](docs/testing.md).
- User-visible changes get a line under *Unreleased* in [CHANGELOG.md](CHANGELOG.md).
- README.md and README.ar.md change together.
- A file move goes in its own commit, with no logic change, so `git blame` keeps the history.

## Versions, branches and releases

- Do the work in the local repository first, then push the branch.
- Every pull request raises the version once: PATCH for fixes, docs and maintenance, MINOR for features, MAJOR for
  breaking changes. Change `version.txt`, `src/ApkShell.App/Package.appxmanifest` and [CHANGELOG.md](CHANGELOG.md),
  and state the old and new version in the description. Never reuse a number.
- After the merge, delete the branch locally and on GitHub.
- CI publishes a new version when it reaches `main`. A change to docs, CI or internals alone has no release: put
  `[skip ci]` in the merge commit, and it ships with the next one.
- Crash, security, data loss and install fixes and new features are released at once. Other fixes are grouped.
- The notes of a release cover every change since the last one.

## Local checks

Install [lefthook](https://lefthook.dev) and run `lefthook install` once. It runs the rule tests before each commit
and the build and all tests before each push. See [docs/testing.md](docs/testing.md#local-checks-lefthook).
