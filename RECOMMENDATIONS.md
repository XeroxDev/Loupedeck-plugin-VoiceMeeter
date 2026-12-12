# VoiceMeeter Plugin - Refactoring Recommendations

**Last Updated:** Version 4.3.1, after the polling and edition detection changes (2026-10-09)
**Status:** 9 of 16 earlier recommendations in place, 7 replaced by the upstream merge; 7 open (4 medium, 3 low priority)

---

## Done Since the Last Update

- **Login/logout thrash** - When VoiceMeeter was not running, the plugin logged in and out every few hundred milliseconds and flooded the log. The remote session is now kept open and probed with `IsServerAvailable()`.
- **Reconnect backoff** - Retries back off from 1 s to 10 s and only reset after a session that lasted 10 s, so a connection that drops straight away can't loop.
- **Refresh failures** - An exception while refreshing only drops the session when VoiceMeeter is unreachable; other failures are logged once a minute.
- **Channel names** - Action groups use VoiceMeeter's own names (`Physical Out · A1`, `Physical In · In 1 · Mic`) instead of `Bus A`…`Bus H`. See `Helpers/ChannelName`.
- **Logging in the state manager's `catch` blocks** - Connect and refresh failures now log the exception (part of #24).
- **#27 Level Display meters never updated** - The state manager now adds every level binding's channel to the `Levels` poller, on registration and after each reconnect, so the poller notifies when a level changes.
- **#28 Level Display presets pointed at the wrong channels** - `Helpers/LevelChannels` computes channel numbers from the edition (2 per hardware strip, 8 per virtual strip, 8 per bus) and offers one stereo preset (left and right bars) per strip and bus, named like the action groups. Saved Left/Right preset ids resolve to the stereo meter; bus presets always use the `Output` level type. Bars use a -60 dB to 0 dB scale with green/yellow/red zones and a baseline, following the Streaming Assistant meter (`Helpers/LevelMeterRenderer`). The fixed `InputChannel`/`OutputChannel` constants are gone.
- **#29 Unlocked state-manager access** - `Register*Target()` refreshes under `_gate` and notifies after releasing it, and callback removal uses the same lock as subscribe and notify.
- **#20 Simpler pollers** - `Parameters` and `Levels` are built from Rx operators (`Interval`, `DistinctUntilChanged`, `Publish().RefCount()`) instead of hand-managed observer lists. Polling runs while subscribed and stops for good on `Dispose()`.
- **#21 Adjustment limits** - `Helpers/AdjustmentLimits` names the gain, EQ, knob and pan ranges used by the adjustment actions.
- **#23 Cleanups lost in the merge** - `BooleanBaseCommand.SingleActionMarker` names the `Int32.MaxValue` suffix of single-action ids, and `SingleBaseAdjustment.ApplyAdjustment` uses `Math.Clamp`.
- **#33 Dead and duplicated code** - Removed `VoicemeeterClient`'s unused observer code, `RawCommand.GetPrimaryTarget()`, `RawCommandBinding.IsOn`, `ChannelSnapshot.Parameter`, the unused `GetCachedImage()`, the duplicate `GetRawCommandTarget()`, and `MasterSectionCount`. Raw Command and the state manager share `Remote.TryGetBooleanParameter()`. Bus actions use `VoiceMeeterHelper.GetBusCount()`. `MasterSectionCount` was not dead: bus actions used it, and it held the correct Basic bus count (2). Replacing it exposed a wrong Basic `StripACount` (2 instead of 1), which gave Basic a third bus and an A2 routing action that do not exist; fixed by setting `StripACount` to 1. Later also removed the state manager's unused `Changed` event and made its `Build*Key()` methods private.
- **#34 Cached-image ownership** - Every snapshot derives from `CachedSnapshot`, whose `GetOrRenderImage()` always returns a copy of the cached image.
- **#35 Fractional dial values** - Dials step from the exact value, so -12.5 dB steps to -11.5 instead of jumping to a whole number first.
- **#30 Running edition** - After each login, `Remote.TryGetRunningVersion()` reads the running edition (`VBVMR_GetVoicemeeterType`). If it differs from the installed one, the plugin logs a warning and switches to it; `VoiceMeeterHelper.Config` follows. Actions already created keep their channel counts until the plugin reloads, as the warning says.
- **#31 Label reads** - Each parameter refresh reads a channel's label at most once and shares it between all bindings on that channel, instead of once per binding (100+ reads per poll on Potato).
- **Level Display froze while another meter was silent** - `LevelsCommand` kept a single binding and subscription, so with two meters only the one drawn last triggered redraws, and every redraw swapped the subscription (whose immediate callback requested another redraw). Each binding now keeps its own subscription, and changes are combined into redraws at about 15 fps. The level poller, the level refresh and the Level Display redraws log stalls and a 5-minute heartbeat; failed `GetLevel` reads are logged; and a poller that faults reconnects instead of stopping silently.
- **#32 Hidden `IsParametersDirty()` errors** - An exception is logged at most once a minute (`Helpers/RateLimitedLog`, also used for refresh failures) and returned as `-1`, so repeated failures reach the three-strikes disconnect instead of freezing buttons silently.

---

## Earlier Recommendations

The upstream v4.2.0 merge replaced the polling and state logic in the base action classes with the shared `VoiceMeeterStateManager` (see [DEVELOPER.md](DEVELOPER.md#architecture-overview)). Several earlier fixes lived in code that no longer exists. They are marked **Replaced** below, with what now covers the same concern.

| # | Recommendation | Version | Status | Notes |
|---|----------------|---------|--------|-------|
| 1 | Replace magic numbers with constants | 4.1.2 | In place | Lost in the merge and restored as `BooleanBaseCommand.SingleActionMarker` (#23). |
| 2 | Use Math.Clamp for value clamping | 4.1.2 | In place | Lost in the merge and restored in `SingleBaseAdjustment.ApplyAdjustment` (#23). |
| 3 | Remove redundant ActionName property | 4.1.2 | In place | |
| 4 | Remove BOM characters from files | 4.1.2 | In place | Files rewritten since then have no BOM; most action files still have one. |
| 5 | Fix CS9107 warning | 4.1.3 | In place | `SingleBaseCommand` now uses a regular constructor. |
| 6 | Optimize gitignore patterns | 4.1.3 | In place | |
| 7 | Add array bounds validation | 4.1.4 | Replaced | `GetButton` is gone; actions look up bindings in a dictionary and ignore unknown ids. |
| 8 | Implement IDisposable for resource cleanup | 4.1.5 | Replaced | Base classes dispose their state-manager subscriptions in `OnUnload`; `StopService()` disposes the pollers. |
| 9 | Remove IsRealClass dead code pattern | 4.1.5 | In place | Kept through the merge. The base-class `IsEnabled` flag was removed with the timeout (#10). The Potato-only actions (FX1/FX2, Delay, Reverb, their Post toggles, EQ Gain 3) still set `IsEnabled = false` on other editions, which now uses the Loupedeck SDK's own property and shows the action as disabled. |
| 10 | Add connection timeout (30s) to prevent hangs | 4.2.0 | Replaced | Would have disabled actions permanently when VoiceMeeter started late. `CreateCommands` now waits without blocking, and the reconnect loop handles late starts and restarts. |
| 11 | Wrap Remote API calls in try-catch blocks | 4.2.0 | Replaced | Reads happen in the state manager, which logs failures and drops the session when VoiceMeeter is unreachable. Writes from base classes are not wrapped. See #24. |
| 12 | Extract duplicate code in GetNewSettings() | 4.2.0 | Replaced | `GetNewSettings()` is gone; refresh logic lives in the state manager. |
| 13 | Replace string parsing with compiled regex | 4.2.0 | Replaced | Action ids are no longer parsed; bindings are stored by id. |
| 14 | Consolidate VoiceMeeter version configuration | 4.2.1 | In place | `VoiceMeeterConfiguration`, now with `TotalBusCount`; `MasterSectionCount` was removed (#33). Basic `StripACount` corrected from 2 to 1. |
| 15 | Add thread safety to Levels observable | 4.2.2 | In place | Channel lock kept. The hand-managed observer lists are gone; Rx's `Publish().RefCount()` handles subscribers (#20). |
| 16 | Add validation to VoiceMeeterService | 4.2.2 | Replaced | `VoiceMeeterService` now delegates to the state manager, which handles connection failures. |

---

## Open Recommendations

### Medium Priority

**17. Handle null from GetTextParameter()** (1h)

- `Remote.GetTextParameter()` returns `null` when the call fails
- Channel labels already handle this (`ChannelName` ignores an empty label); check the remaining callers

**24. Log failures when writing to VoiceMeeter** (1h)

- `BooleanBaseCommand.RunCommand` and `SingleBaseAdjustment.ApplyAdjustment`/`RunCommand` call `Remote.SetParameter` without a try/catch
- `RawCommand.RunCommand` and `RawAdjustment.ApplyAdjustment` catch every exception and return `false` without logging, so a typo in a script fails silently
- The state manager's connect and refresh `catch` blocks now log the exception (done)

**25. Observe errors from fire-and-forget CreateCommands()** (1h)

- Action constructors call `CreateCommands(...).ConfigureAwait(false)` and discard the task, so any exception is lost
- Replaces the earlier #19, whose startup half was resolved upstream (the application now waits for `StartService` explicitly)

**26. Verify application-plugin behaviour** (testing)

- Upstream changed `HasNoApplication` from `true` to `false`, making this an application plugin linked to the VoiceMeeter process
- Confirm how this affects action visibility and profile switching in Logi Options+ on each supported device

### Low Priority

**18. Enable Nullable Reference Types** (16h - deferred)

- Enable `<Nullable>enable</Nullable>` in the project file
- Annotate nullable types throughout the codebase

**22. Improve Plugin Unload Error Handling** (0.5h)

- Upstream now disposes the pollers via `StopService()` in `Unload()` (done)
- `Unload()` still swallows exceptions silently; log them instead

**36. Add automated tests and a CI build** (4h)

- There is no test project, and the only workflow (`draft-release.yml`) runs release-please without building
- Start with logic that doesn't need VoiceMeeter: `ChannelName`, `LevelChannels`, the `LevelMeterRenderer` maths, Raw Command script building and `%toggle%` handling, state-key normalisation and the reconnect backoff
- Add a `dotnet build` job on pull requests; the Loupedeck SDK reference (`PluginApi.dll`) has to be made available to the runner

---

## Summary

- **Earlier recommendations:** 9 in place, 7 replaced by the upstream architecture
- **Open:** 7 (4 medium, 3 low priority)
- **Estimated remaining effort:** about 7.5 hours plus device testing, excluding nullable reference types

### Next Steps

1. Check the Level Display fixes (#27, #28) and the edition switch (#30) on a device
2. Error visibility: log failed writes (#24), observe `CreateCommands()` errors (#25), handle null text parameters (#17) and log `Unload()` errors (#22)
3. Add tests and a CI build (#36)
4. Verify application-plugin behaviour on devices (#26)
