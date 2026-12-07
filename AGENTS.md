# AGENTS.md

Instructions for AI coding agents (Claude Code, Codex, Copilot, Cursor, etc.) working in this repository.
Humans should follow them too.

## Versioning: Semantic Versioning 2.0.0 is mandatory

YawLab follows [SemVer 2.0.0](https://semver.org/) strictly. Version numbers are `MAJOR.MINOR.PATCH`.

| Change | Bump | Examples |
|---|---|---|
| Breaking change to user-visible behaviour, saved data, settings file format, hotkeys or CLI flags | **MAJOR** | settings file no longer readable by older versions, a hotkey reassigned, a build flag removed |
| New backwards-compatible feature | **MINOR** | new game in the yaw database, new HUD option, new page |
| Backwards-compatible bug fix, performance, docs, refactor with no behaviour change | **PATCH** | fix a conversion rounding bug, fix a layout glitch |

Rules:

1. **Never pick a version number by feel.** Derive it from the changes since the last tag using the table above.
2. **Never move, delete or rewrite an existing tag**, and never reuse a version number.
3. Tags are `vMAJOR.MINOR.PATCH` (e.g. `v1.2.0`). Pre-releases use `-alpha.N`, `-beta.N`, `-rc.N`.
4. **Releases are fully automated and must only go through automation.** The version lives in `version.txt` (the single source of truth; `Directory.Build.props` reads it into the assembly version) and the changelog in `CHANGELOG.md`. Both are updated only by release-please (`.github/workflows/release.yml`), which keeps a release PR titled `chore: 发布 vX.Y.Z` open on `main`. Merging that PR creates the tag, the GitHub Release and the uploaded portable zip.
   - **Never** edit `version.txt`, `.release-please-manifest.json` or `CHANGELOG.md` by hand, never create or push tags, never create GitHub Releases manually, never run `gh release create`.
   - To influence the next version, write the correct commit type (see below). To force a specific version, add a `Release-As: X.Y.Z` footer to a commit, and explain why.
   - `docs/RELEASE_NOTES.md` is the frozen history up to v1.1.0; do not add new sections to it.
5. A change to the measurement or conversion maths (`src/YawLab.Core/SensitivityMath.cs`, `src/YawLab.Core/MeasurementState.cs`, `assets/games.json` yaw values) that changes any computed result is at least MINOR, and MAJOR if previously saved results would now be interpreted differently. Call it out explicitly in the commit body.

## Commits: Conventional Commits are mandatory

Every commit message and every PR title must follow [Conventional Commits 1.0.0](https://www.conventionalcommits.org/), because the version bump is computed from them.

**Language: commit messages and PR titles are written in Chinese.** The `type`, optional `scope`, `!` and footer keywords (`BREAKING CHANGE:`, `Release-As:`) stay in English because tools parse them; the summary and body are in Chinese. The `pr-title` workflow rejects PR titles whose summary has no Chinese.

```
feat(hud): 支持选择显示器和角落位置

HUD 之前固定在主显示器右上角，现在可以在设置里选择。
```

```
<type>(<optional scope>)!: <中文简述>

<可选正文：改了什么、为什么>

<可选脚注，例如 BREAKING CHANGE: 中文说明>
```

- `feat:` → MINOR, `fix:` / `perf:` → PATCH.
- `!` after the type/scope, or a `BREAKING CHANGE:` footer → MAJOR.
- `docs:`, `style:`, `refactor:`, `test:`, `build:`, `ci:`, `chore:` → no release on their own and hidden from the changelog.
- Do not label a behaviour change as `refactor:` or `chore:` to avoid a bump. If users can notice it, it is `feat` or `fix`.
- Suggested scopes: `measure`, `convert`, `games`, `hud`, `hotkeys`, `ui`, `core`, `build`, `ci`.
- One logical change per commit. Squash-merge PRs; the PR title becomes the commit message, so it must be Conventional too.

Before finishing a task, state in your summary which SemVer bump your change implies and why.

## Build and test

- .NET 10 SDK (pinned by `global.json`). `dotnet test tests/YawLab.Core.Tests` runs the unit tests on any OS. `./build.ps1 -Test -Package` (PowerShell 7, Windows) builds the app, runs the tests and builds both portable zips; CI runs it on `windows-latest`. The WPF app also compiles on Linux (`EnableWindowsTargeting`) but only runs on Windows.
- Keep platform-independent logic in `src/YawLab.Core` (net10.0, no WPF/Win32) so it stays testable everywhere.
- Saved files (settings, samples, custom presets) must stay readable by v1.x and vice versa; serialize only through `JsonCompat`.
- All tests must pass before a commit. Never skip, delete or weaken a test to get green.
- Keep the core behaviour intact: relative mouse moves via `SendInput`, no memory reading, no injection into game processes.
