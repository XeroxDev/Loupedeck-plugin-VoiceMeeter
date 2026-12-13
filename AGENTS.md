# AGENTS.md

Instructions for AI coding assistants working in this repository (Claude Code, Copilot, Cursor, Codex and others). People: see `README.md`, `CONTRIBUTING.md` and `DEVELOPER.md`.

## What this project is

A Logi Actions SDK plugin (C#, .NET 10, Windows only) that controls the [VoiceMeeter](https://voicemeeter.com) audio mixer (Standard, Banana or Potato) from Loupedeck devices: mute, gain, routing and other per-channel buttons and dials, Level Display meters, and Raw Command and Raw Adjustment actions for any VoiceMeeter parameter or script. It talks to VoiceMeeter through `VoicemeeterRemote64.dll`, with Reactive Extensions pollers and a central state cache (`VoiceMeeterStateManager`). The manifest lists the Loupedeck CT family only.

This is a **fork** of [XeroxDev/Loupedeck-plugin-VoiceMeeter](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter). The fork's code has diverged a long way from upstream; see "Branch strategy" before syncing, and `CHANGES_SINCE_FORK.md` for what differs. Release history: `CHANGELOG.md`.

## Commands

Run from the repo root. Paths in `<...>` are placeholders.

| Task | Command | Side effects |
| --- | --- | --- |
| Build | `dotnet build src/VoiceMeeterPlugin.sln` | Writes `VoiceMeeterPlugin.link` into `%LOCALAPPDATA%\Logi\LogiPluginService\Plugins\`, so Logi Plugin Service loads this build the next time it loads the plugin |
| Safe build | `dotnet build src/VoiceMeeterPlugin.sln "-p:PluginDir=<scratch-dir>/pluginlink/"` | Writes the `.link` file into the scratch folder instead (what CI does) |
| Test | `dotnet test --project tests/VoiceMeeterPlugin.Tests` | None: the test project compiles the plugin's SDK-free files itself and doesn't build the plugin project |
| Clean | `dotnet clean src/VoiceMeeterPlugin.sln` | Also deletes the `.link` file, so the service falls back to the installed copy |
| Lint and analysis | The build (warnings are errors in both projects; the test project also runs the .NET analysers and code style); Markdown: `rumdl check .` | As for the build; `rumdl` has none |
| Dependency audit | `dotnet list src/VoiceMeeterPlugin.sln package --vulnerable --include-transitive`, and the same for `tests/VoiceMeeterPlugin.Tests` | None |
| Secret scan | `gitleaks git --redact` | None |
| Hooks (once per clone) | `git config core.hooksPath .githooks` | None |
| Package and verify | `./scripts/build-package-verify.ps1` | Builds Release without a scratch `PluginDir`, so it rewrites the real `.link` file to point at `bin/Release`. Uses the global LogiPluginTool, and falls back to Windows Sandbox when Smart App Control blocks it |
| Package, as CI | `dotnet tool restore`, then `dotnet logiplugintool pack bin/Release VoiceMeeterPlugin.lplug4` and `dotnet logiplugintool verify VoiceMeeterPlugin.lplug4` | None outside the repo |

Details:

- **A build changes what the device runs.** The plugin build points Logi Plugin Service at its output; the change takes effect when the service next loads the plugin (restart it from Logi Options+). A build in a second clone or worktree takes the device over the same way. Agents and parallel work use the safe build.
- **A rebuild that didn't take effect.** The service sometimes refuses to load the new build. `%LOCALAPPDATA%\Logi\LogiPluginService\Logs\plugin_logs\VoiceMeeter.log` then reads `Cannot load plugin from '...' because plugin 'VoiceMeeter' is already loaded`, and the old code keeps running and writing to the same log. Check for that line and the DLL's timestamp before debugging new code. Don't kill `LogiPluginService.exe` without asking: it drives all of the user's Logitech devices.
- The build needs `PluginApi.dll` and `SkiaSharp.dll`, and the tests need `PluginApi.dll`, all installed with Logi Options+ (`C:\Program Files\Logi\LogiPluginService\`).
- LogiPluginTool is a local tool pinned in `dotnet-tools.json`, the same version CI uses.

## Must follow

<!-- Shared by every project that uses this template. Keep this block as it is; add project rules in the next section. -->

- **Commits:** Conventional Commits (`type(scope): description`; types feat, fix, refactor, test, docs, chore, build, ci; `!` for breaking changes), explaining why, not just what. One logical change per commit, with the build and tests green. The `commit-msg` hook checks the format.
- **Where work goes:** people, and AI sessions a person is watching, commit to `main` (unless "Branch strategy" below says otherwise). Autonomous agents with no one reviewing each step work on a short-lived `agent/<topic>` branch (in its own worktree when local), open a PR and stop. They never merge their own PR or push to `main`.
- **Tests first** for new logic and bug fixes: a failing test, then the code. Never delete or weaken a test to make it pass. Keep logic out of I/O, UI and framework code so it can be tested.
- **Zero warnings:** the build, analysers and lint run with warnings as errors.
- **Secrets:** never commit secrets, tokens, keys or personal data. The `pre-commit` hook runs gitleaks.
- **External input and APIs:** treat all external input as untrusted. Don't write an external API call or data model from memory: check it against the docs, a vendored spec or a real response.
- **Markdown** must pass `rumdl check .`: blank lines around headings, lists and code blocks; no bare URLs; generics such as `List<T>` in backticks; ordered lists that increment.
- **GitHub Actions:** pin every action to a commit SHA; a top-level `permissions: contents: read`; wider scopes only on the job that needs them.
- **Ask first** before breaking changes, new dependencies, schema or API changes, deleting code, authentication, cryptography, data storage, new network calls, or permission changes.
- **Docs:** when behaviour, architecture, dependencies or commands change, update the docs below in the same commit.

## Project rules

- **Commit messages are the changelog.** release-please builds `CHANGELOG.md` and the release notes from the `feat`, `fix` and `perf` subjects on `main`, so write those subjects for users. Never edit `CHANGELOG.md` or the version numbers (csproj, `LoupedeckPackage.yaml`, `.release-please-manifest.json`) by hand: the release PR does.
- **Keep the upstream references.** The README badges and issue links, the clone URL in `DEVELOPER.md`, `CODEOWNERS` (`@XeroxDev`) and the author and company in the manifest and csproj deliberately name XeroxDev. Don't repoint them to furtiveloki.
- **Never rename what users' buttons are stored by:** the action classes in `src/VoiceMeeterPlugin/Actions/` and their namespace, the parameter keys from `GetActionParameterName`, and the action-editor control names (`name`, `api`, `channel_preset`, `bgcolor` and so on). Renaming any of them breaks buttons users have already placed.
- **VoiceMeeter parameters:** check names, ranges and script syntax against `VOICEMEETER_REMOTE_API.md` (gathered by probing a running VoiceMeeter, with how to re-run the probe) or VB-Audio's `VoicemeeterRemoteAPI.pdf`. If a parameter isn't there, say so and probe it rather than guessing. Text from VoiceMeeter (channel labels) and from users (Raw Command scripts, colours) is untrusted input.
- **Testable code:** the test project links individual SDK-free source files (see `VoiceMeeterPlugin.Tests.csproj`). Put new logic in such a file under `Helpers/` or `Library/Voicemeeter/`, link it, and keep actions, drawing and `Remote` calls out of it. Take time from a `TimeProvider` or an Rx `IScheduler` so tests don't wait (`ManualTimeProvider`, `HistoricalScheduler`).
- **Connection changes need the manual scenarios.** Tests can't run VoiceMeeter. After changing the state manager, pollers, reconnect or offline handling, run the "Connection scenarios to check" in `DEVELOPER.md` with VoiceMeeter, or list them as untested.
- **`PluginApi.dll` and `SkiaSharp.dll`** are supplied by Logi Plugin Service at runtime: never commit or ship them (`<Private>false</Private>`; CI fails a package that contains them).
- **GitHub CLI:** a clone with the `upstream` remote can resolve `gh` to XeroxDev's repo. Pass `-R furtiveloki/Loupedeck-plugin-VoiceMeeter`, or run `gh repo set-default furtiveloki/Loupedeck-plugin-VoiceMeeter` once. Never open issues or PRs on upstream without asking.

## Branch strategy

This fork keeps its own flow on top of the "Where work goes" rule above.

- **Everyday work** goes to `main` as that rule says. `main` has a ruleset requiring PRs that the owner bypasses on push: "Bypassed rule violations" in the push output is expected, not an error. Outside contributors and autonomous agents open PRs, which are squash-merged.
- **Releases** come from release-please (`.github/workflows/release.yml`, described in `DEVELOPER.md` under "Releasing"):
  1. Each push to `main` updates the release PR (branch `release-please--branches--main--components--VoiceMeeterPlugin`). GitHub doesn't run CI on a PR the workflow opened: approve its runs, or push a commit to the release branch, which starts normal runs.
  2. release-please writes double blank lines that fail rumdl's MD012: fix them on the release branch.
  3. Merging the release PR creates the `vX.Y.Z` tag and a **draft** release; the workflow builds the `.lplug4` once CI passes on that commit and attaches it. The owner tries it on a device and publishes the draft by hand. Agents never publish a release.
  4. A `release-as` pin in `release-please-config.json` is temporary: remove it once that version is tagged.
- **Upstream syncs** (from `upstream`, XeroxDev's `main`) follow the pattern of the 4.3.0 and 5.0.0 sync, because both sides rewrote the same core code and a conflict merge risks subtle breakage:
  1. Work on a `sync/upstream-<version>` branch. Record the merge without taking upstream's content: `git merge -s ours upstream/main`, subject `Merge upstream XeroxDev/main (v<version>), keeping the fork's code`.
  2. Port each upstream fix the fork needs as its own commit, after checking whether the fork has the same problem. Record every upstream commit's fate (ported, already done, not ported and why) in the table in `CHANGES_SINCE_FORK.md`.
  3. Open a PR and merge it with **a merge commit, never a squash**: the merge parent is what stops the next sync offering the same upstream commits again.
  4. The next release PR then lists upstream's commits: trim them from both `CHANGELOG.md` on the release branch and the PR body (the release notes come from the body). Keep the compare links on the fork's own tags; upstream's tags (such as `v5.0.0`) aren't in the fork.
- Commits aren't required to be signed here, because upstream syncs bring in unsigned commits.

## Where to look

Read these when the task needs them, not all up front.

| When you are | Read |
| --- | --- |
| Getting oriented | `DEVELOPER.md` ("Architecture Overview" and "Project Structure") |
| Adding or changing an action | `DEVELOPER.md` ("Plugin Components"), then `API.md` for the base classes and helpers |
| Calling VoiceMeeter or using a parameter | `VOICEMEETER_REMOTE_API.md` (DLL functions, numbering, level channels, script syntax, parameters, gotchas) |
| Changing connection, polling or reconnect code | `DEVELOPER.md` ("How it fits together" and "Connection scenarios to check") |
| Adding tests | `DEVELOPER.md` ("Automated tests") and `tests/VoiceMeeterPlugin.Tests/VoiceMeeterPlugin.Tests.csproj` |
| Changing CI, packaging or releases | `DEVELOPER.md` ("Packaging", "Releasing", "Continuous integration") and "Branch strategy" above |
| Syncing with upstream, or asking why the fork differs | `CHANGES_SINCE_FORK.md` |
| Picking up refactoring work | `RECOMMENDATIONS.md` (open recommendations) |
| Writing SDK code (actions, adjustments, action editors, rendering, lifecycle) | The `logi-sdk` skill from the `logi-actions-sdk` plugin |

`RELEASE_4.2.0.md` is historical: the code it describes was replaced in the 4.2.0 upstream merge.

## Docs that must change with the code

<!-- docs-sync and pr-checker read this table. -->

| Doc | Must change when |
| --- | --- |
| `README.md` | Actions, channel names, Raw Command syntax or anything else users see changes |
| `CHANGELOG.md` | Never by hand: release-please writes it from the commit subjects |
| `DEVELOPER.md` | Architecture, timings, project structure, build, test, packaging, release or CI steps change |
| `API.md` | A class, base-class constructor, public member or helper described there is added, changed or removed |
| `VOICEMEETER_REMOTE_API.md` | The plugin starts using a DLL function or parameter not listed, or one is found to behave differently |
| `CHANGES_SINCE_FORK.md` | An upstream sync is done (the per-commit table), or a fork change replaces or reverts something described there |
| `RECOMMENDATIONS.md` | An open recommendation is done, or a new one is found |
| `CONTRIBUTING.md` | Setup, contribution steps or the PR process change |
| `AGENTS.md` | Commands, rules, the branch strategy or the layout change |
| `docs/adr/` | A decision that is hard to reverse, or chosen over a real alternative, is made or changed (new ADR; never rewrite an accepted one) |

## CI

- `.github/workflows/build.yml` ("Build and test"), check `build-and-test`: Release build with the scratch `PluginDir`, the tests, the NuGet vulnerability check for both projects, the check that `PluginApi.dll` and `SkiaSharp.dll` aren't shipped, pack, verify and the package check. This is the check that proves the tests passed. The release gate requires it by name: rename the job and `REQUIRED` in `release.yml` together.
- `.github/workflows/codeql.yml` ("CodeQL"), checks `Analyze (csharp)` and `Analyze (actions)`: on pushes and PRs to `main`, and weekly. Also required by the release gate.
- `.github/workflows/secret-scan.yml` ("Secret scan"), check `gitleaks`: scans the whole git history with a pinned gitleaks binary whose SHA-256 is checked. Dependabot doesn't update it: bump `GITLEAKS_VERSION` and `GITLEAKS_SHA256` together.
- `.github/workflows/markdown-lint.yml` ("Markdown Lint"), check `rumdl`: only on pushes and PRs that change a `.md` file or `.markdownlint.json`. `CHANGELOG.md` is excluded (`.markdownlintignore`).
- `.github/workflows/release.yml` ("Release"), pushes to `main` only: release-please, then, for a new release, `ci-passed` (waits for every check on the tagged commit), `build` and `attach`. It doesn't run on PRs.
