# VoiceMeeter Plugin - Refactoring Recommendations

**Last Updated:** Version 4.3.1, after merging upstream v4.2.0 (2026-10-06)
**Status:** 7 of 16 earlier recommendations still in place, 9 replaced by the upstream merge; 9 open

---

## Earlier Recommendations

The upstream v4.2.0 merge replaced the polling and state logic in the base action classes with the shared `VoiceMeeterStateManager` (see [DEVELOPER.md](DEVELOPER.md#architecture-overview)). Several earlier fixes lived in code that no longer exists. They are marked **Replaced** below, with what now covers the same concern.

| # | Recommendation | Version | Status | Notes |
|---|----------------|---------|--------|-------|
| 1 | Replace magic numbers with constants | 4.1.2 | Replaced | `SINGLE_ACTION_MARKER` is gone; `BooleanBaseCommand` uses the literal `2147483647` again. See #23. |
| 2 | Use Math.Clamp for value clamping | 4.1.2 | Replaced | `SingleBaseAdjustment.ApplyAdjustment` clamps with if/else again. See #23. |
| 3 | Remove redundant ActionName property | 4.1.2 | In place | |
| 4 | Remove BOM characters from files | 4.1.2 | In place | Applied to `BooleanBaseCommand.cs` only; other files still have BOMs. |
| 5 | Fix CS9107 warning | 4.1.3 | In place | `SingleBaseCommand` now uses a regular constructor. |
| 6 | Optimize gitignore patterns | 4.1.3 | In place | |
| 7 | Add array bounds validation | 4.1.4 | Replaced | `GetButton` is gone; actions look up bindings in a dictionary and ignore unknown ids. |
| 8 | Implement IDisposable for resource cleanup | 4.1.5 | Replaced | Base classes dispose their state-manager subscriptions in `OnUnload`; `StopService()` disposes the pollers. |
| 9 | Remove IsRealClass dead code pattern | 4.1.5 | In place | Kept through the merge. The base-class `IsEnabled` flag was removed with the timeout (#10). The Potato-only actions (FX1/FX2, EQ Gain 3) still set `IsEnabled = false` on other editions, which now uses the Loupedeck SDK's own property and shows the action as disabled. |
| 10 | Add connection timeout (30s) to prevent hangs | 4.2.0 | Replaced | Would have disabled actions permanently when VoiceMeeter started late. `CreateCommands` now waits without blocking, and the reconnect loop handles late starts and restarts. |
| 11 | Wrap Remote API calls in try-catch blocks | 4.2.0 | Replaced | Reads happen in the state manager, which drops the session and reconnects on failure. Writes from base classes are not wrapped. See #24. |
| 12 | Extract duplicate code in GetNewSettings() | 4.2.0 | Replaced | `GetNewSettings()` is gone; refresh logic lives in the state manager. |
| 13 | Replace string parsing with compiled regex | 4.2.0 | Replaced | Action ids are no longer parsed; bindings are stored by id. |
| 14 | Consolidate VoiceMeeter version configuration | 4.2.1 | In place | `VoiceMeeterConfiguration` |
| 15 | Add thread safety to Levels observable | 4.2.2 | In place | Channel lock kept; upstream added a disposed guard and made the `Parameters` observer list thread-safe. |
| 16 | Add validation to VoiceMeeterService | 4.2.2 | Replaced | `VoiceMeeterService` now delegates to the state manager, which handles connection failures. |

---

## Open Recommendations

### Medium Priority

**17. Handle null from GetTextParameter()** (1h)
- `Remote.GetTextParameter()` returns `null` when the call fails
- Channel labels already handle this (`ReadChannelLabel` falls back to a default name); check the remaining callers

**24. Log failures when writing to VoiceMeeter** (1h)
- `BooleanBaseCommand.RunCommand` and `SingleBaseAdjustment.ApplyAdjustment`/`RunCommand` call `Remote.SetParameter` without a try/catch
- Several `catch` blocks in `VoiceMeeterStateManager` (`TryConnectAsync`, `RefreshFromParameters`, `RefreshFromLevels`) log at most a generic warning and discard the exception itself, which makes disconnects hard to diagnose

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

---

## Summary

- **Earlier recommendations:** 7 in place, 9 replaced by the upstream architecture
- **Open:** 9 (4 medium priority, 5 low priority)
- **Estimated remaining effort:** about 7 hours plus device testing, excluding nullable reference types

### Next Steps
1. Verify application-plugin behaviour on devices (#26)
2. Add logging to silent catch blocks and VoiceMeeter writes (#24)
3. Observe `CreateCommands` errors (#25)
