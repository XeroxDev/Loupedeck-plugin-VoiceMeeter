# VoiceMeeter Plugin - Refactoring Recommendations

**Last Updated:** Version 4.3.1, after a full review of the codebase (2026-10-09)
**Status:** 7 of 16 earlier recommendations still in place, 9 replaced by the upstream merge; 20 open (3 high, 8 medium, 9 low priority)

---

## Done Since the Last Update

- **Login/logout thrash** - When VoiceMeeter was not running, the plugin logged in and out every few hundred milliseconds and flooded the log. The remote session is now kept open and probed with `IsServerAvailable()`.
- **Reconnect backoff** - Retries back off from 1 s to 10 s and only reset after a session that lasted 10 s, so a connection that drops straight away can't loop.
- **Refresh failures** - An exception while refreshing only drops the session when VoiceMeeter is unreachable; other failures are logged once a minute.
- **Channel names** - Action groups use VoiceMeeter's own names (`Physical Out · A1`, `Physical In · In 1 · Mic`) instead of `Bus A`…`Bus H`. See `Helpers/ChannelName`.
- **Logging in the state manager's `catch` blocks** - Connect and refresh failures now log the exception (part of #24).

---

## Earlier Recommendations

The upstream v4.2.0 merge replaced the polling and state logic in the base action classes with the shared `VoiceMeeterStateManager` (see [DEVELOPER.md](DEVELOPER.md#architecture-overview)). Several earlier fixes lived in code that no longer exists. They are marked **Replaced** below, with what now covers the same concern.

| # | Recommendation | Version | Status | Notes |
|---|----------------|---------|--------|-------|
| 1 | Replace magic numbers with constants | 4.1.2 | Replaced | `SINGLE_ACTION_MARKER` is gone; `BooleanBaseCommand` uses the literal `2147483647` again. See #23. |
| 2 | Use Math.Clamp for value clamping | 4.1.2 | Replaced | `SingleBaseAdjustment.ApplyAdjustment` clamps with if/else again. See #23. |
| 3 | Remove redundant ActionName property | 4.1.2 | In place | |
| 4 | Remove BOM characters from files | 4.1.2 | In place | Applied to `BooleanBaseCommand.cs` only; most action files and the `Library/Voicemeeter` files still have BOMs. |
| 5 | Fix CS9107 warning | 4.1.3 | In place | `SingleBaseCommand` now uses a regular constructor. |
| 6 | Optimize gitignore patterns | 4.1.3 | In place | |
| 7 | Add array bounds validation | 4.1.4 | Replaced | `GetButton` is gone; actions look up bindings in a dictionary and ignore unknown ids. |
| 8 | Implement IDisposable for resource cleanup | 4.1.5 | Replaced | Base classes dispose their state-manager subscriptions in `OnUnload`; `StopService()` disposes the pollers. |
| 9 | Remove IsRealClass dead code pattern | 4.1.5 | In place | Kept through the merge. The base-class `IsEnabled` flag was removed with the timeout (#10). The Potato-only actions (FX1/FX2, Delay, Reverb, their Post toggles, EQ Gain 3) still set `IsEnabled = false` on other editions, which now uses the Loupedeck SDK's own property and shows the action as disabled. |
| 10 | Add connection timeout (30s) to prevent hangs | 4.2.0 | Replaced | Would have disabled actions permanently when VoiceMeeter started late. `CreateCommands` now waits without blocking, and the reconnect loop handles late starts and restarts. |
| 11 | Wrap Remote API calls in try-catch blocks | 4.2.0 | Replaced | Reads happen in the state manager, which logs failures and drops the session when VoiceMeeter is unreachable. Writes from base classes are not wrapped. See #24. |
| 12 | Extract duplicate code in GetNewSettings() | 4.2.0 | Replaced | `GetNewSettings()` is gone; refresh logic lives in the state manager. |
| 13 | Replace string parsing with compiled regex | 4.2.0 | Replaced | Action ids are no longer parsed; bindings are stored by id. |
| 14 | Consolidate VoiceMeeter version configuration | 4.2.1 | In place | `VoiceMeeterConfiguration`. `MasterSectionCount` is unused and wrong for standard Voicemeeter; see #33. |
| 15 | Add thread safety to Levels observable | 4.2.2 | In place | Channel lock kept; upstream added a disposed guard and made the `Parameters` observer list thread-safe. `Levels.Subscribe`/`Notify` still use the observer list without a lock. |
| 16 | Add validation to VoiceMeeterService | 4.2.2 | Replaced | `VoiceMeeterService` now delegates to the state manager, which handles connection failures. |

---

## Open Recommendations

### High Priority

**27. Level Display meters never update after connecting** (1h)
- `RefreshFromLevels()` only runs at connect (`RefreshAll`) and when the `Levels` poller notifies
- The poller only reads channels added with `Levels.AddChannel()`, which nothing calls, so it returns early on every tick and never notifies
- Result: a Level Display button shows the level at the moment of connecting or registering and then stays still. Confirm on a device, then either register each level binding's channel with the poller or have the poller tick drive `RefreshFromLevels()` directly (it already reads every registered level snapshot)

**28. Level Display presets point at the wrong channels on most editions** (2h)
- `InputChannel`/`OutputChannel` in `Defines.cs` assume two level channels per strip and per bus (e.g. `VaioLeft = 6`, `AuxLeft = 8`, `A2Left = 2`)
- In the Remote API, virtual inputs have 8 level channels each and every bus has 8 output channels, and the number of hardware strips differs per edition. On Banana, `AUX - Left` (8) is VAIO channel 3; on Potato, `VAIO - Left` (6) is hardware strip 4; `Bus A2 - Left` (2) is A1 channel 3 on every edition
- Compute the channel number from the edition and the strip/bus index (hardware strip `i` → `2i`; virtual strip `j` → `2 × hwCount + 8j`; bus `k` → `8k`), and only offer presets that exist on the detected edition. Check the layout against the Remote API documentation first

**29. State-manager dictionaries are read and written without the lock** (2h)
- `Register*Target()` adds the definition under `_gate`, then calls `Refresh*Target(key)` outside it. That refresh writes `_booleanSnapshots`/`_adjustmentSnapshots` while the poller thread may be enumerating them inside `RefreshFromParameters()`
- Actions register from thread-pool continuations in `CreateCommands()` while the 50 ms poller is already running, so this happens at every start and reconnect. A concurrent `Dictionary` write can throw or corrupt the dictionary
- `CallbackRegistration.Dispose()` locks the callback list itself, while `Subscribe()` and `NotifyKeyChanged()` use `_gate`, so unsubscribing can race with a notification
- Take `_gate` for the whole refresh in `Register*Target()` and notify after releasing it (as `RefreshFromParameters()` does), and lock callback removal on `_gate`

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

**30. Use the running VoiceMeeter edition, not only the installed one** (2h)
- `Remote.Initialize()` picks the edition once, from the uninstall registry entry and the files in the install folder. `VoiceMeeterHelper.Config` then caches the channel counts for the life of the process
- If the install folder holds more than one edition, or the user switches edition, the plugin creates actions for channels that don't exist (or misses some), and the Potato-only actions are enabled or disabled wrongly
- After login, read the running edition with `VBVMR_GetVoicemeeterType` (already called by `IsServerAvailable()`), log a mismatch, and prefer it. Action counts are fixed when actions are created, so a change still needs a plugin reload; say so in the log

**31. Read each channel label once per refresh** (1h)
- Every boolean and adjustment refresh calls `Remote.GetTextParameter("…Label")` for its own channel, under `_gate`
- On Potato there are well over 100 per-channel bindings (A1–A5 and B1–B3 routing alone is 64), so each dirty poll, which happens every 50 ms while a fader moves, makes 100+ extra label reads for 16 channels
- Read the 16 labels once at the start of `RefreshFromParameters()` and pass them to the per-target refreshes

**32. Log instead of hiding errors from IsParametersDirty()** (0.5h)
- `Remote.IsParametersDirty()` catches every exception and returns `0` ("no change"), with a `TODO` about a memory exception
- A failing poll therefore looks like a quiet VoiceMeeter: buttons stop updating and nothing reaches the log or the disconnect logic
- Log the exception (rate limited, as `HandleRefreshFailure` does) and return a negative value so the existing three-strikes disconnect applies

### Low Priority

**18. Enable Nullable Reference Types** (16h - deferred)
- Enable `<Nullable>enable</Nullable>` in the project file
- Annotate nullable types throughout the codebase

**20. Simplify Parameters Observable** (2h)
- `Parameters` and `Levels` still manage observer lists by hand (now with locks)
- Consider Rx operators such as `Publish().RefCount()`

**21. Extract Magic Numbers in Adjustments** (1h)
- Create a constants class for gain/comp/gate limits
- Replace hardcoded `-60`, `12` and similar values

**22. Improve Plugin Unload Error Handling** (0.5h)
- Upstream now disposes the pollers via `StopService()` in `Unload()` (done)
- `Unload()` still swallows exceptions silently; log them instead

**23. Restore small cleanups lost in the merge** (0.5h)
- Named constant for the `2147483647` single-action marker (#1)
- `Math.Clamp` in `SingleBaseAdjustment.ApplyAdjustment` (#2)

**33. Remove dead and duplicated code** (1h)
- `VoicemeeterClient` implements `IObservable<Single>` with an observer list that nothing uses; it only needs `Dispose()` → `Remote.Logout()`
- `RawCommand.GetPrimaryTarget()` is unused; `RawCommandBinding.IsOn` and `ChannelSnapshot.Parameter` are never read
- `VoiceMeeterStateManager.GetRawCommandTarget()` and `NormalizeRawCommandTarget()` are identical, and `TryGetBooleanState()` is duplicated in `RawCommand.TryReadBooleanState()`
- `VoiceMeeterConfiguration.MasterSectionCount` / `GetMasterSectionCount()` are unused, and the value for standard Voicemeeter (2) doesn't match its three buses
- The usage comments on `Parameters` and `Levels` describe an API that no longer exists (`parameters.Parameters(...)`, `new Levels(channels, 20)`)

**34. Make cached-image ownership consistent** (0.5h)
- `GetBooleanImage()` returns a copy of its cached image, but `GetAdjustmentImage()`, `GetRawCommandImage()`, `GetRawAdjustmentImage()` and `GetLevelImage()` return the cached instance itself
- Pick one rule (copy everywhere, or document that the SDK never disposes returned images) so a disposed image can't end up in the cache

**35. Keep fractional values when turning a dial** (0.5h)
- `SingleBaseAdjustment.ApplyAdjustment()` casts the current value to `Int32` before adding the dial step, so a gain of -12.5 dB set in VoiceMeeter jumps to -12 or -11 on the first turn
- Round consistently, or step from the exact value and clamp

**36. Add automated tests and a CI build** (4h)
- There is no test project, and the only workflow (`draft-release.yml`) runs release-please without building
- Start with logic that doesn't need VoiceMeeter: `ChannelName`, Raw Command script building and `%toggle%` handling, state-key normalisation, level channel mapping (#28) and the reconnect backoff
- Add a `dotnet build` job on pull requests; the Loupedeck SDK reference (`PluginApi.dll`) has to be made available to the runner

---

## Summary

- **Earlier recommendations:** 7 in place, 9 replaced by the upstream architecture
- **Open:** 20 (3 high, 8 medium, 9 low priority)
- **Estimated remaining effort:** about 22 hours plus device testing, excluding nullable reference types

### Next Steps
1. Fix the Level Display: meters that never move (#27) and wrong preset channels (#28)
2. Lock the state-manager dictionaries during registration (#29)
3. Use the running VoiceMeeter edition (#30) and read labels once per refresh (#31)
4. Verify application-plugin behaviour on devices (#26)
