# Changes Since Fork

This fork ([furtiveloki/Loupedeck-plugin-VoiceMeeter](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter)) branched from [XeroxDev/Loupedeck-plugin-VoiceMeeter](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter) at upstream **v4.1.0** (commit `82c13aa`, "ci: ignore release prs"). This document covers everything that has changed since then: the fork's own work, the upstream v4.2.0 release merged into it, and work done after that merge.

For the current state of individual code-review items, see [RECOMMENDATIONS.md](RECOMMENDATIONS.md). For architecture and API details, see [DEVELOPER.md](DEVELOPER.md) and [API.md](API.md).

## Contents

1. [Version history](#1-version-history)
2. [Upgrading from upstream v4.1.0](#2-upgrading-from-upstream-v410)
3. [User-facing changes](#3-user-facing-changes)
4. [Connection and reliability](#4-connection-and-reliability)
5. [Internal changes](#5-internal-changes)
6. [Build, packaging and tooling](#6-build-packaging-and-tooling)
7. [Documentation](#7-documentation)
8. [Fork changes later replaced](#8-fork-changes-later-replaced)
9. [Upstream 4.3.0 and 5.0.0 sync](#9-upstream-430-and-500-sync)

---

## 1. Version history

| Version | Date | Where | Summary |
|---|---|---|---|
| 4.1.0 | 2025-03-25 | Upstream | Fork point. Added level meters. |
| 4.1.2, 4.1.3 | 2026-02-20 | Fork | Version bumps only (not tagged). Code cleanups and documentation. |
| 4.2.0 | 2026-02-21 | Fork | Connection timeout, try/catch around Remote API calls, code tidy-up. **Not the same release as upstream's 4.2.0.** |
| 4.2.1 | 2026-02-21 | Fork | Edition configuration consolidated into `VoiceMeeterConfiguration`. |
| 4.2.2 | 2026-02-21 | Fork | Thread safety in `Levels`, validation in `VoiceMeeterService`. |
| 4.3.0 | 2026-02-21 | Fork | Level Display channel presets. |
| 4.3.1 | 2026-02-21 | Fork | Action groups laid out like the VoiceMeeter UI. Last tagged fork release (`v4.3.1`). |
| 4.2.0 | 2026-07-05 | Upstream | Shared state manager, reworked auto-reconnect, raw script support. Merged into the fork on 2026-10-06. |
| *Unreleased* | 2026-10-06 onwards | Fork | Upstream merge, reconnect fixes, channel naming, stereo level meters, edition detection, poller fault recovery, .NET 10. |
| 4.3.0 | 2026-12-05 | Upstream | Native crash fix, startup fixes, Raw Command script state, session re-login. |
| 5.0.0 | 2026-12-05 | Upstream | Targets .NET 10. Synced into the fork on 2026-12-12 (see [section 9](#9-upstream-430-and-500-sync)). |

The project files say **5.0.0**, upstream's latest release, so the fork's next release (from release-please) numbers above it. Everything since the `v4.3.1` tag is unreleased.

### Version number overlap with upstream

The fork's 4.2.0–4.3.1 releases were published before upstream released its own 4.2.0. The two 4.2.0 releases contain different changes. Upstream's later releases may also reuse 4.2.x and 4.3.x numbers for changes the fork does not have. When comparing versions between the two repositories, compare commits, not version numbers.

---

## 2. Upgrading from upstream v4.1.0

Existing Loupedeck profiles keep working. Action ids and saved settings are unchanged, with these visible differences:

- **Action list groups are renamed.** Channel actions are grouped by VoiceMeeter's own channel names, such as `Physical In · In 1 · Mic` or `Physical Out · A1`, instead of the strip label or `Bus A`–`Bus H`. Bound actions are not affected; only the names in the action picker change. See [README.md](README.md#51-finding-channel-actions).
- **Button labels change.** The second line of a channel button shows the channel id plus the label, for example `In 1 · Mic`.
- **Level Display presets meter in stereo.** A preset now meters a whole strip or bus as a stereo pair. Buttons saved with the old Left or Right presets resolve to the stereo meter for the same strip or bus. The Custom preset still meters one channel.
- **Level Display looks different.** Meters use a −60 to 0 dB scale with green, yellow and red zones, instead of a linear bar. The *Foreground Color* setting is now called *Bar Color*. A saved colour still applies; leave it empty to get the coloured zones.
- **The plugin follows the VoiceMeeter process.** The plugin is now an application plugin linked to the VoiceMeeter process (Basic, Banana or Potato, 32- or 64-bit) instead of a universal plugin.

---

## 3. User-facing changes

### Level Display

- **Channel presets** (fork 4.3.0). Pick a strip or bus from a list instead of typing raw level channel numbers.
- **Presets cover every strip and bus** on the running edition, named like the action groups. Earlier presets used fixed channel numbers that pointed at the wrong channels on most editions. Bus presets always use the output level type.
- **Stereo meter.** One preset per strip or bus, drawn as a stereo pair. The button title shows the louder channel in dB.
- **New meter rendering** (`LevelMeterRenderer`): −60 to 0 dB scale, zones at −20 dB and −10 dB, a 2 px baseline per channel, drawn at the size the Loupedeck SDK asks for. The background defaults to black.
- **Meters now move.** Level Display buttons never updated after connecting, because no channels were ever added to the level poller. Every level binding now registers its channels on creation and after each reconnect.
- **Multiple meters update together.** With two or more Level Display buttons, only the last one drawn used to refresh. Each button now has its own subscription, and meters redraw at most every 66 ms (about 15 fps).

### Channel naming and grouping

- **Groups named after VoiceMeeter's channels** (`ChannelName`): kind, id and label, e.g. `Physical In · In 1 · Mic`, `Virtual In · VAIO`, `Physical Out · A1`, `Virtual Out · B1`. This replaces both the fork 4.3.1 grouping (`Hardware Input #N`, `Bus A`–`H`) and upstream's label-only names.
- **Default names come from one place.** Group names and button labels always agree, because the default channel names live in the state manager.

### Raw Command and Raw Adjustment (upstream v4.2.0)

- Raw Command runs **scripts** with several commands separated by commas, semicolons or new lines.
- Raw Command supports **toggles and multi-actions**.
- Raw command probing is silent for write-only VoiceMeeter commands.
- Validation and lifecycle are tighter; the unsupported RawAdjustment textbox format is removed and validation matches parsing.
- Raw commands now update when the value changes outside the plugin.
- README documents Raw Command scripting.

### Editions

- **The running edition is detected** after each login (`VBVMR_GetVoicemeeterType`). If it differs from the installed edition, the plugin switches to it and logs a warning. Actions already created keep their channel counts until the plugin reloads.
- **Basic has two buses** (A1 and B1). The plugin used to count three on Basic, offering a third bus and an A2 routing action that do not exist, and naming B1 "A2" in groups and Level Display presets.

### Other upstream v4.2.0 fixes

- Crash on recent Loupedeck / Logi Plugin Service versions, and an exception on shutdown.
- Saving configuration routing.
- Unregistering on plugin load.
- Copy-paste bugs in the base classes' unload code (`OnUnload` called `OnLoad`; also fixed separately in the fork).
- Invalid action ids no longer fall through to array access.
- Action image rendering and render frequency.
- Broken Discord support link.

---

## 4. Connection and reliability

Upstream v4.2.0 replaced the per-action polling with a shared `VoiceMeeterStateManager` and a new auto-reconnect loop. The fork then fixed several problems in it.

- **No more login/logout thrash when VoiceMeeter is not running.** `VBVMR_Login` returning 1 (not running) still opens a session. The plugin never logged out, so the next attempt returned −2 (already logged in), which was treated as success, failed its refresh and disconnected, every few hundred milliseconds. The plugin now tracks the open session, probes for the server with `VBVMR_GetVoicemeeterType` instead of logging in again, treats −2 as an error (logs out and retries once), and routes every logout through `Remote.Logout`.
- **Reconnect backoff.** Retries back off from 1 s to 10 s. The backoff only resets after a session that stayed up for at least 10 s, so a connection that drops straight after connecting cannot cause a tight loop. Pending reconnect signals are drained instead of each triggering a retry.
- **Non-fatal refresh errors keep the session.** A refresh failure disconnects only when VoiceMeeter is actually unreachable (`Remote.IsServerAvailable`). Other exceptions are logged, rate limited to once a minute.
- **Pollers recover from faults.** A faulted Rx poller never ticks again, so buttons and meters froze with nothing in the log. Both the parameter and level pollers now log the exception and drop the session, and the reconnect loop starts fresh pollers.
- **`IsParametersDirty` errors are visible.** Exceptions are logged (rate limited) and return −1, so repeated failures reach the disconnect logic instead of silently freezing buttons.
- **Registration no longer races the poller.** `Register*Target` refreshes under the state lock and notifies after releasing it; callback removal uses the same lock.
- **Fewer label reads.** Each channel label is read at most once per parameter refresh and shared by all bindings on that channel.
- **Diagnostics.** The log now records:
  - the waiting-for-VoiceMeeter state once, then every 5 minutes, plus session duration on disconnect;
  - level polls 1 s or more apart, with a 5-minute heartbeat (poll count, stalls, longest gap, slowest read);
  - level refreshes taking 250 ms or more;
  - failed level reads other than −3 (no level), once a minute;
  - slow Level Display redraws, with a 5-minute heartbeat.
- `SendError` no longer throws into its callers when reporting status fails.
- `VoiceMeeterService.StartService` now blocks until started, and plugin unload stops the service before logging out.
- **"VM offline" placeholder** (from upstream 5.0.0). Once Voicemeeter has been unreachable for 3 s, counted from a disconnect or from plugin start, every button shows a dashed "VM offline" image instead of its last state or a blank button. Upstream shows it as soon as the connection drops; the delay keeps the last state on the buttons during the short drops the fork reconnects from in a second or two (`OfflineIndicator`).
- **Raw actions redraw less** (from upstream 5.0.0). A Raw Command or Raw Adjustment redraw repaints all of that action's buttons, so changes are collapsed into at most one redraw every 75 ms (`RedrawCoalescer`). Raw targets that no button has drawn for 30 s, such as previews from typing in the action editor, are released and no longer polled (`TargetRegistry`).

---

## 5. Internal changes

### Architecture

- **`VoiceMeeterStateManager`** (upstream v4.2.0) owns polling, connection state and rendering for all actions. Actions register bindings by id and receive snapshots; they no longer poll or parse action ids themselves.
- Snapshots derive from `CachedSnapshot`, whose `GetOrRenderImage` always returns a copy of the cached image, so callers cannot dispose the cached one.
- `Parameters` and `Levels` are built from Rx operators (`Publish().RefCount()`) instead of hand-managed observer lists. `Levels` keeps a channel lock and adds a disposed guard and `SequenceEqual` change detection.
- Unused state manager members removed (`Changed` event); `Build*Key` methods are private.

### New helpers

| Helper | Purpose |
|---|---|
| `ChannelName` | Names every strip and bus by kind, id and label. |
| `LevelChannels` | Maps strips and buses to level channels per edition (2 per hardware strip, 8 per virtual strip, 8 per bus). |
| `LevelMeterRenderer` | dB-scaled stereo meter drawing, with the bar maths kept separate from drawing. |
| `AdjustmentLimits` | Named ranges for gain, EQ, knob and pan. |
| `RateLimitedLog` | Rate-limited error and warning logging. |
| `OfflineIndicator` | When buttons show the "VM offline" placeholder: after 3 s without a connection. |
| `RedrawCoalescer` | At most one redraw per 75 ms for Raw Command and Raw Adjustment (upstream). |
| `TargetRegistry` | Tracks Raw Command and Raw Adjustment targets and releases those idle for 30 s (upstream). |
| `VoiceMeeterConfiguration` | Per-edition strip and bus counts, including `TotalBusCount`. |

### Base classes and actions

- Base action classes are `abstract`.
- The `isRealClass` constructor parameter is removed from all base classes and the concrete actions.
- The redundant `ActionName` property is removed; `SingleBaseCommand` gains upstream's `IsWidget`.
- Value clamping uses `Math.Clamp`; magic numbers are named constants (`SingleActionMarker`, `AdjustmentLimits`).
- Dials step from the exact value, so fractional settings are no longer truncated.
- Bus actions use `VoiceMeeterHelper.GetBusCount` (A buses + B buses) instead of `MasterSectionCount`. `MasterSectionCount` was not dead code: it held the correct bus count. Replacing it exposed a wrong A bus count for Basic (2 instead of 1), which is now fixed.
- `GetChannelLabel` is renamed `GetChannelGroupName`.

### Removed dead code

`VoicemeeterClient` observer code, `RawCommand.GetPrimaryTarget`, `RawCommandBinding.IsOn`, `ChannelSnapshot.Parameter`, `GetCachedImage`, the duplicate `GetRawCommandTarget`, and the fixed `InputChannel`/`OutputChannel` level constants in `Defines.cs`. Raw Command and the state manager share `Remote.TryGetBooleanParameter`.

### Remote API wrapper

- `Remote.IsServerAvailable` is public; `Remote.Logout` tracks the session.
- `Remote.GetLevel` logs failed reads.
- `RemoteWrapper` binds `VBVMR_GetVoicemeeterType` (32- and 64-bit), used both to check for a running server and to detect the edition.

### Dependencies

- `System.Reactive` 6.0.1 → 6.1.0.

---

## 6. Build, packaging and tooling

- **Automated tests.** `tests/VoiceMeeterPlugin.Tests` (xunit.v3) compiles the plugin's SDK-free sources directly and covers `RawScript`, `OfflineIndicator`, `RedrawCoalescer` and `TargetRegistry`, with a fake clock and Rx's virtual-time scheduler. CI runs it on every push and pull request.
- **`.link` file uses an absolute path**, so the Logi Plugin Service finds the build output regardless of how the build was started. `Directory.Build.props` resolves `bin/` and `obj/` from the props file's own directory instead of `$(SolutionDir)`, and the plugin directory is created if missing.
- **Packaging script** `scripts/build-package-verify.ps1` (upstream) builds Release, packs it into `artifacts/VoiceMeeterPlugin-<version>.lplug4` and verifies it.
- `.lplug4` packages are no longer tracked in git; they are written to the ignored `artifacts/` folder.
- `.gitignore` rebuilt for a Loupedeck plugin project.
- `launchSettings.json` added for debugging.
- release-please draft PRs fixed (upstream). `.release-please-manifest.json` is kept in step with the project version.
- Build warning CS9107 in `SingleBaseCommand` and a stray BOM in `BooleanBaseCommand` removed.

---

## 7. Documentation

New or rewritten since the fork:

| Document | Content |
|---|---|
| [README.md](README.md) | Finding channel actions; Raw Command scripting. |
| [DEVELOPER.md](DEVELOPER.md) | Architecture, working examples, build output paths, packaging, versioning, connection test scenarios. |
| [API.md](API.md) | Full reference for the state manager, base classes, helpers, snapshots, channel naming and reconnect behaviour. |
| [VOICEMEETER_REMOTE_API.md](VOICEMEETER_REMOTE_API.md) | Every VoicemeeterRemote DLL export and the script parameters for Strip, Bus, Command, Fx, Patch, Option, Recorder and VBAN, checked against Potato 3.1.2.2. |
| [RECOMMENDATIONS.md](RECOMMENDATIONS.md) | Code review items with status (open, in place, replaced). |
| [RELEASE_4.2.0.md](RELEASE_4.2.0.md) | Fork 4.2.0 release notes, with a note on what the merge replaced. |

---

## 8. Fork changes later replaced

The upstream v4.2.0 merge replaced the polling and state logic in the base action classes, which removed several fork changes. They are listed here so the fork's 4.2.0–4.3.1 release notes are not mistaken for current behaviour.

| Fork change | Release | What happens now |
|---|---|---|
| 30-second connection timeout | 4.2.0 | Removed. It disabled actions permanently when VoiceMeeter started late. The plugin waits without blocking and the reconnect loop handles late starts and restarts. |
| try/catch around Remote API calls in actions | 4.2.0 | Reads moved to the state manager, which logs failures and drops the session when VoiceMeeter is unreachable. |
| `UpdateState()` extracted from `GetNewSettings()` | 4.2.0 | `GetNewSettings()` is gone; refresh logic lives in the state manager. |
| Compiled regex for action id parsing | 4.2.0 | Action ids are no longer parsed; bindings are stored by id. |
| Validation in `VoiceMeeterService` | 4.2.2 | The service delegates to the state manager, which handles connection failures. |
| `IDisposable` on base classes, `IsEnabled` flag | 4.3.1 | Removed. Actions dispose their state manager subscriptions on unload. |
| Grouping by `Hardware Input #N` / `Virtual Input #N` / `Bus A`–`H` | 4.3.1 | Replaced by VoiceMeeter channel names (see [section 3](#channel-naming-and-grouping)). |
| Left and Right Level Display presets | 4.3.0 | Replaced by one stereo preset per strip or bus; old ids still resolve. |

Still in place from the fork's releases: abstract base classes, `isRealClass` removal, the `OnUnload` fix, absolute `.link` path, `VoiceMeeterConfiguration`, the `Levels` channel lock and the Level Display channel presets (now extended).

---

## 9. Upstream 4.3.0 and 5.0.0 sync

On 2026-12-12 the fork was synced with upstream's 17 commits after 4.2.0 (up to 5.0.0). Both sides had rewritten the same core code, so the merge commit records upstream's history without its content (`git merge -s ours`), and each upstream change was then ported on its own commit after checking whether the fork had the same problem. Upstream changes not listed as ported are not in the fork, and a later sync won't offer them again.

| Upstream commit | What it does | In the fork |
|---|---|---|
| `9da63ba` | Serializes Remote API calls, refuses them while logged out, 512-char string buffer | Ported, including the fork's `GetVoicemeeterType` call. |
| `1610045` | Dial jump when the scale factor isn't 1; per-button tracking; redraw coalescing | Dial fix and per-button tracking for Raw Command and Raw Adjustment ported, then `RedrawCoalescer` and `TargetRegistry`, with an injectable scheduler and clock for tests. `PerfCounters` not ported (upstream removed it again in `d168ade`). |
| `cfcd914` | Log out on process exit and after a failed login | Process-exit logout ported. Not ported: logging out when Voicemeeter isn't running, because the fork keeps that session open on purpose. |
| `948f1c9`, `cc3e162`, `7abbedf` | Startup race, thread-safe action setup, register the 210 built-in targets on first use | Ported together (`OnDemandTargets`). |
| `d168ade` | Image sizing, "VM offline" placeholder, process-watching reconnect loop | Raw Adjustment sizing ported (Level Display already did it). Offline placeholder ported, shown after 3 s offline rather than at once. Not ported: the reconnect loop (conflicts with the fork's backoff and kept-open session). |
| `11adc36` | Hand out copies of cached images | Already in the fork (`CachedSnapshot.GetOrRenderImage`). |
| `e91a401`, `82416dc`, `78d8b38` | Raw Command script state and quoted commas | Ported (`RawScript`). Script buttons now follow upstream's rule: on while Voicemeeter matches the script. |
| `01c01f3` | Log in again when Voicemeeter silently drops the session | Ported (`FrozenLevelsDetector`, 1 s health check). |
| `7ec58c5` | Raw Command docs and known limitations | Known limitations added to the README; the script docs were already there. |
| `25e7964` | Target .NET 10 | Already done in the fork (`net10.0` with a Windows-only assembly attribute; upstream uses `net10.0-windows`). Its `minimumLoupedeckVersion` rise to 6.4.0 was missed in the sync and ported after 5.1.0. |
| `ee4a758` | Pack in Windows Sandbox when Smart App Control blocks LogiPluginTool | Taken as is (`scripts/build-package-verify.ps1`). |
| `2b8d446`, `2e8dee9` | Release commits for 4.3.0 and 5.0.0 | Not ported. The fork's version was set to 5.0.0 instead. |
