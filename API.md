# API Reference

Reference for the plugin's internal classes. For architecture and how-to guides, see [DEVELOPER.md](DEVELOPER.md).

## Core Classes

### VoiceMeeterPlugin

Main plugin class.

```csharp
public class VoiceMeeterPlugin : Plugin
```

**Properties:**

- `UsesApplicationApiOnly` - `true` (API-only plugin)
- `HasNoApplication` - `false` (application plugin, linked to VoiceMeeter through `VoiceMeeterApplication`)

**Methods:**

- `VoiceMeeterPlugin()` - Initializes `PluginLog` and `PluginResources`
- `Load()` - Empty; the connection is started by `VoiceMeeterApplication`
- `Unload()` - Calls `VoiceMeeterService.Instance.StopService()`, then logs out of the VoiceMeeter Remote API

---

### VoiceMeeterApplication

Links the plugin to the VoiceMeeter application and starts the connection.

```csharp
public class VoiceMeeterApplication : ClientApplication
```

**Constructor:**

- Calls `VoiceMeeterService.Instance.StartService(this)` and waits for it. This makes one connection attempt (it does not launch VoiceMeeter), then hands off to a background reconnect loop, so it returns quickly whether or not VoiceMeeter is running.

**Methods:**

- `GetProcessName()` - Returns `"voicemeeter"`
- `GetApplicationStatus()` - Returns `ClientApplicationStatus.Unknown`
- `IsProcessNameSupported(String processName)` - `true` if the process name contains any of: `voicemeeter`, `voicemeeter_x64`, `voicemeeterpro`, `voicemeeterpro_x64`, `voicemeeter8`, `voicemeeter8x64`

---

## Base Classes

All three base classes are `abstract`. Concrete actions must be `public` and non-abstract to be discovered by the Loupedeck service. All base classes set `IsWidget = true`.

### SingleBaseCommand

Base for simple push buttons that run a single action.

```csharp
public abstract class SingleBaseCommand : PluginDynamicCommand
{
    protected SingleBaseCommand(String actionName, String description, String groupName, Action action);
}
```

**Parameters:**

- `actionName` - Display name shown on the device
- `description` - Description in the configuration UI
- `groupName` - Group in the action list (e.g. `"Special"`)
- `action` - Delegate run when the button is pressed

**Behaviour:**

- `GetCommandImage` - Draws the display name on the inactive colour
- `RunCommand` - Invokes `action`

---

### BooleanBaseCommand

Base for on/off toggles such as Mute, Solo, A1–A5 and B1–B3.

```csharp
public abstract class BooleanBaseCommand : PluginMultistateDynamicCommand
{
    public BooleanBaseCommand(Boolean isStrip, SKColor? activeColor = null, SKColor? inactiveColor = null);
}
```

**Parameters:**

- `isStrip` - `true` for `Strip[n]` parameters, `false` for `Bus[n]` parameters
- `activeColor` - Background when on (default `ColorHelper.Active`)
- `inactiveColor` - Background when off (default `ColorHelper.Inactive`)

**Methods:**

- `CreateCommands(Int32 stripCount, String cmd, Int32 offset, String displayName = null)` - One toggle per channel, controlling `Strip[i + offset].{cmd}` (or `Bus[...]`)
- `CreateCommands(Int32 stripCount, String cmd, Int32 specialCount, Int32 offset, String displayName = null)` - `specialCount` toggles per channel, controlling `Strip[i + offset].{cmd}{1..specialCount}` or `Bus[...]` (used for numbered parameters such as `A1`–`A5`)

`CreateCommands` waits (without blocking a thread) until `VoiceMeeterService.Connected` is `true`, then creates a state-manager binding for each parameter and adds it to the action list. Each parameter is grouped by its channel name (see [Channel names](#channel-names)).

**States:** `Off` (0), `On` (1)

**Behaviour:**

- `OnLoad` / `OnUnload` - Subscribe to / unsubscribe from state-manager change callbacks
- `RunCommand` - Inverts the cached state, writes it to VoiceMeeter and updates the cache
- `GetCommandImage` / `GetCommandDisplayName` - Read from the state manager's cache

**Action parameter format:** `VM-Strip{index}-{cmd}{special}`, where `special` is `SingleActionMarker` (`Int32.MaxValue`, `2147483647`) for single toggles. Saved actions store these ids, so the marker must never change.

---

### SingleBaseAdjustment

Base for dial adjustments such as Gain, Pan, Comp and Gate.

```csharp
public abstract class SingleBaseAdjustment : PluginDynamicAdjustment
{
    public SingleBaseAdjustment(Boolean hasRestart, Boolean isStrip, Int32 minValue = AdjustmentLimits.KnobMin, Int32 maxValue = AdjustmentLimits.KnobMax, Int32 scaleFactor = 1);
}
```

**Parameters:**

- `hasRestart` - Passed to `PluginDynamicAdjustment`; when `true`, pressing the dial resets the value to 0
- `isStrip` - `true` for `Strip[n]`, `false` for `Bus[n]`
- `minValue` / `maxValue` - Range in dial steps (after scaling). Use the constants in `Helpers/AdjustmentLimits`; the default is VoiceMeeter's 0..10 knob range
- `scaleFactor` - Dial steps per VoiceMeeter unit. VoiceMeeter value = dial value / `scaleFactor` (e.g. Pan uses `-5..5` with `scaleFactor: 10` for `-0.5..0.5`)

**Methods:**

- `CreateCommands(Int32 stripCount, String cmd, Int32 offset, String displayName = null)` - One adjustment per channel, controlling `Strip[i + offset].{cmd}` (or `Bus[...]`)

**Behaviour:**

- `ApplyAdjustment` - Adds the dial delta to the exact cached value (so a fractional value such as -12.5 dB steps to -11.5), clamps it to `minValue..maxValue` and writes it to VoiceMeeter
- `RunCommand` - Sets the parameter to 0
- `GetAdjustmentImage` - Volume bar from the state manager. Background is grey when the channel is muted, red when the value is above 0, otherwise green for strips and grey for buses. Values are shown rounded to 2 decimal places.

**Action parameter format:** `VM-Strip{index}-{cmd}`

---

### Channel names

Every strip and bus is named by `Helpers/ChannelName`, built from its fixed VoiceMeeter identity plus the user's label from VoiceMeeter (`Strip[i].Label` / `Bus[i].Label`), if there is one:

| Channel | Kind | Id |
|---|---|---|
| Strip, index < hardware input count | `Physical In` | `In 1`, `In 2`, … |
| Strip, index ≥ hardware input count | `Virtual In` | `VAIO`, `AUX`, `VAIO3` |
| Bus, index < `StripACount` | `Physical Out` | `A1`, `A2`, … |
| Bus, index ≥ `StripACount` | `Virtual Out` | `B1`, `B2`, … |

- **Group name** (action list), from `VoiceMeeterStateManager.GetChannelGroupName(isStrip, channelIndex)`: `Physical Out · A1`, or `Physical In · In 1 · Mic` with a label
- **Short name** (second line on the button image): `A1`, or `In 1 · Mic` with a label

A label that is empty or only repeats the id is ignored. Channel indexes are absolute (`index + offset`), so actions that only cover virtual inputs are still named `VAIO`, `AUX`, …. Group names are read when the actions are created, so a renamed channel shows its new group name after the plugin reloads; the button image picks it up on the next refresh.

---

## Editor Actions

These actions are configured in the Loupedeck action editor rather than created per channel.

### RawCommand

Toggles any VoiceMeeter parameter, or runs a VoiceMeeter script.

**Editor fields:** `name` (required), `api` (required), `oncolor`, `offcolor`

**`api` field:**

- A single parameter (e.g. `Strip[0].Mute`) - toggles it between 0 and 1. If the parameter can't be read back (write-only commands), it is set to 1.
- A script (contains `=` or `;`), e.g. `Strip[0].Mute = %toggle%; Bus[0].Mono = 1` - commands can be separated by `;`, `,` or new lines, and all run in one `Remote.SetParameters` call. Commas inside quoted text don't split. `%toggle%` is replaced with the inverse of the parameter's current value. The button is on while Voicemeeter matches the script: every readable numeric assignment holds its value (`%toggle%` counts as 1); with no readable assignment the script has no state. Parsing and these rules live in `Library/Voicemeeter/RawScript`.

### RawAdjustment

Adjusts any numeric VoiceMeeter parameter with a dial.

**Editor fields:** `name`, `api`, `steps`, `min`, `max` (all required), `bgcolor`, `fgcolor`

- `steps` - Amount per dial step; decimals allowed (e.g. `0.5`)
- `min` / `max` - Whole numbers only

### LevelsCommand ("Level Display")

Shows a live stereo level meter for a strip or bus: one bar for the left channel and one for the right, with the name above them. Drawn by `Helpers/LevelMeterRenderer` (see below).

**Editor fields:** `name` (required), `channel_preset` (required), `channel_number`, `channel_type` (required), `bgcolor`, `fgcolor`, `textcolor`

- `channel_preset` - Any strip or bus on the detected edition, named like the action groups (e.g. `Physical In · In 1`, `Physical Out · A2`), or `Custom` to meter the single channel `channel_number` (0–99). Channel numbers come from `Helpers/LevelChannels` (see below).
- `channel_type` - `PreFaderInput`, `PostFaderInput`, `PostMuteInput` or `Output`. Bus presets always use `Output`; strip presets use `PostFaderInput` if `Output` is selected. `Custom` uses the type as selected.
- `bgcolor` - Background colour; black if empty
- `fgcolor` ("Bar Color") - One colour for the bars; if empty, bars use level zones: green, yellow from -20 dB, red from -10 dB
- `textcolor` ("Name Color") - Colour of the name text; white if empty

Preset ids are `preset_strip1`, `preset_vaio`, `preset_a1`, `preset_b1` and so on. Ids saved by the earlier single-channel presets (`preset_strip1_left`, `preset_a1_right`, …) still resolve, to the stereo meter of the same strip or bus. A preset for a strip or bus the edition doesn't have shows no image.

The action's display name is the name plus the louder channel in dB (e.g. `Mic - -18 dB`, or `Mic - silent`).

**Redrawing:** one command instance serves every Level Display button, and an action-editor command can only redraw all of its buttons at once (`ActionImageChanged()`). Each button's binding has its own subscription, kept until unload. A level change only marks the meters dirty, and a timer redraws them at most every 66 ms (about 15 fps), however often levels change. Diagnostics:

- A warning, at most every 30 s, when a meter was on screen and the host hasn't asked for images 1 s after a redraw request.
- An Info heartbeat every 5 minutes: bindings, redraws requested, images served, slow redraws, and the worst redraw latency.

### LoadCommand

Loads a VoiceMeeter settings file. It is a profile action that asks for a path.

---

## Services

### VoiceMeeterService

Singleton entry point. It forwards everything to its `VoiceMeeterStateManager`.

```csharp
public sealed class VoiceMeeterService
```

**Properties:**

- `Instance` - Singleton instance
- `StateManager` - The shared `VoiceMeeterStateManager`
- `Connected` - Same as `StateManager.Connected`

**Methods:**

- `Task StartService(ClientApplication application)` - Calls `StateManager.StartAsync`
- `void StopService()` - Calls `StateManager.Stop`

---

### VoiceMeeterStateManager

Owns the VoiceMeeter connection, polling, a cache of every bound parameter, and the rendered button images. Actions don't talk to the pollers directly.

```csharp
public sealed class VoiceMeeterStateManager : IDisposable
```

**Connection:**

- `Boolean Connected`
- `Task StartAsync(ClientApplication application)` - Makes one connection attempt, then starts the background reconnect loop
- `void Stop()` - Stops reconnecting, disconnects, clears all callbacks and cached state
- `void Dispose()` - Same as `Stop()`; later connection attempts are ignored

**Reconnect behaviour:**

- While disconnected, retries after 1 s, doubling the wait up to 10 s
- The wait only resets to 1 s after a session that stayed connected for at least 10 s, so a connection that drops straight after connecting can't cause a tight reconnect loop. Reconnect signals raised while waiting are absorbed rather than triggering an immediate retry.
- While connected, a negative result from the parameter poller counts as a failure. After 3 failures in a row the session is dropped and the reconnect loop starts. Failures during the first 5 s after connecting are ignored.
- If a poller faults (its `onError` runs), the error is logged and the session is dropped, so the reconnect loop starts new pollers instead of leaving a poller that has stopped for good.
- An exception while refreshing cached state drops the session only if `Remote.IsServerAvailable()` says VoiceMeeter is unreachable. Otherwise (e.g. a faulty subscriber callback) it is logged, at most once a minute with a count of suppressed failures (`Helpers/RateLimitedLog`), and the session is kept.
- Each parameter refresh reads every channel label at most once and shares it between the bindings on that channel.
- Logging stays quiet while VoiceMeeter is not running: the first failed attempt is logged, then a reminder every 5 minutes. A dropped session logs how long it lasted.

**Bindings:** a binding describes one thing an action displays. Its `StateKey` identifies the cached snapshot, so actions bound to the same parameter share one snapshot.

| Binding | Created with | Used by |
|---|---|---|
| `BooleanBinding` | `CreateBooleanBinding(...)` | `BooleanBaseCommand` |
| `AdjustmentBinding` | `CreateAdjustmentBinding(...)` | `SingleBaseAdjustment` |
| `RawCommandBinding` | `CreateRawCommandBinding(...)` | `RawCommand` |
| `RawAdjustmentBinding` | `CreateRawAdjustmentBinding(...)` | `RawAdjustment` |
| `LevelBinding` | `CreateLevelBinding(...)` | `LevelsCommand` |

**Typical use from an action:**

1. `Create*Binding(...)` - Build the binding
2. `Register*Target(binding)` - Start tracking it. Reads the current value under the state lock and notifies subscribers if it changed. Level bindings also add their channels to the `Levels` poller. Each method also has an overload taking the state key and the binding's fields separately.
3. `Subscribe(binding, callback)` (or `Subscribe(String key, Action callback)`) - Get a callback when its cached state changes, and once straight away if it is already cached; dispose the result in `OnUnload`
4. Read cached state and images (see below)
5. After writing to VoiceMeeter, `Update*State(binding, ...)` - Update the cache so the button redraws immediately: `UpdateBooleanTargetState`, `UpdateAdjustmentTargetState`, `UpdateRawCommandState`, `UpdateRawAdjustmentState`

**Reading cached state** (each also has an overload taking the state key):

| Binding | State | Images and names |
|---|---|---|
| `BooleanBinding` | `GetChannelSnapshot(binding)` | `GetBooleanImage(binding, state, parameterName = null)`, `GetBooleanDisplayName(binding, state)` |
| `AdjustmentBinding` | `GetChannelSnapshot(binding)` | `GetAdjustmentImage(binding, imageSize)` |
| `RawCommandBinding` | `GetRawCommandState(binding)` | `GetRawCommandImage(binding)` |
| `RawAdjustmentBinding` | `GetRawAdjustmentValue(binding)` | `GetRawAdjustmentImage(binding)` |
| `LevelBinding` | `GetLevelSnapshot(binding)` | `GetLevelImage(binding, width, height)`, `GetLevelDisplayName(binding)` |

**Snapshot types:** `ChannelSnapshot` (`Label`, `Value`, `IsMuted`, `IsOn`; booleans and adjustments), `RawCommandSnapshot`, `RawAdjustmentSnapshot` and `LevelSnapshot` (`Values` per channel). All derive from `CachedSnapshot`, which holds the `Key` and the rendered images. Treat snapshots as read-only; change state through `Update*State`.

**Other:**

- `String GetChannelGroupName(Boolean isStrip, Int32 channelIndex)` - See [Channel names](#channel-names)

Images are rendered when the cached state changes and reused until it changes again. Every `Get*Image` returns a copy of the cached image (`CachedSnapshot.GetOrRenderImage`), so callers can't affect the cache.

---

## Library Classes

### Remote

Static wrapper for the VoiceMeeter Remote API (`VoicemeeterRemote64.dll`).

```csharp
public static class Remote
```

**Connection:**

```csharp
Task<IDisposable> Initialize(RunVoicemeeterParam voicemeeterType, ClientApplication application) // detects the installed edition, loads the DLL, logs in, then switches to the running edition; null if VoiceMeeter is unavailable
Task<Boolean> Login(RunVoicemeeterParam voicemeeterType, Boolean startIfMissing = true)
void Logout()
Boolean IsServerAvailable()          // whether the open session can reach a running VoiceMeeter
Boolean TryGetRunningVersion(out RunVoicemeeterParam version) // edition of the running VoiceMeeter (VBVMR_GetVoicemeeterType)
RunVoicemeeterParam Version { get; set; } // edition in use
```

**Edition:** the first `Initialize()` works out the installed edition from the uninstall registry entry and the files in the install folder, so the plugin knows the channel counts even when VoiceMeeter isn't running. After every successful login, `Initialize()` reads the running edition and, if it differs (the install folder can hold more than one edition, or the user switched), logs a warning and switches `Version` to it. `VoiceMeeterHelper.Config` follows `Version`. Actions already created keep the channel counts and Potato-only state they were created with until the plugin reloads.

`Login` keeps one remote session open. If VoiceMeeter isn't running, the DLL still opens a session and attaches once VoiceMeeter starts, so later calls only check `IsServerAvailable()` instead of logging in again. An unexpected "already logged in" response logs out and retries once. Always close the session with `Remote.Logout()`.

**Parameters:**

```csharp
Single GetParameter(String parameter)
Boolean TryGetBooleanParameter(String parameter, out Boolean value) // reads a 0/1 parameter without reporting an error; false if unreadable
String GetTextParameter(String parameter)       // null if the call fails
void SetParameter(String parameter, Single value)
void SetTextParameter(String parameter, String value)
void SetParameters(String script)    // runs a VoiceMeeter script
Int32 IsParametersDirty()            // > 0 changed, 0 unchanged, < 0 error; an exception from the DLL is logged (once a minute) and returned as -1
```

**Levels:**

```csharp
Single GetLevel(LevelType type, Int32 channel)
```

**Commands:**

```csharp
void Start(RunVoicemeeterParam type)  // launch VoiceMeeter
void Show()
void Shutdown()
void Restart()                        // restart audio engine
void Eject()                          // eject cassette
void Reset()                          // reset ALL configuration
void Load(String configurationFileName)
void Save(String configurationFileName)
```

**Parameter examples:**

- `Strip[0].Gain` - Gain in dB (-60 to 12)
- `Strip[0].Mute`, `Strip[0].Solo`, `Strip[0].A1` - 0 or 1
- `Strip[0].Label`, `Bus[0].Label` - Text
- `Bus[0].Gain`, `Bus[0].Mute`, `Bus[0].Mono`

For every DLL function and parameter name, see [VOICEMEETER_REMOTE_API.md](VOICEMEETER_REMOTE_API.md).

---

### Parameters

Polls `Remote.IsParametersDirty()` every 50 ms and publishes any non-zero result. Built from Rx operators (`Interval`, `Where`, `Publish().RefCount()`): polling runs while at least one observer is subscribed and stops for good on `Dispose()`.

```csharp
public sealed class Parameters : IObservable<Int32>, IDisposable
```

### Levels

Polls `Remote.GetLevel` for every channel added with `AddChannel` every 75 ms and publishes the levels (in the order the channels were added) when any of them changes (`DistinctUntilChanged`). With no channels it never publishes, so the state manager adds the channel of every registered level binding, both on registration and when it creates a new poller after connecting. Like `Parameters`, polling runs while subscribed and stops for good on `Dispose()`.

Diagnostics:

- A warning, at most every 30 s, when two polls are 1 s or more apart. A slow subscriber also delays the next poll, so this catches slow refreshes as well as slow reads. The state manager also warns when a single level refresh takes 250 ms or more.
- An Info heartbeat every 5 minutes: polls, channels, stalls, the longest gap between polls and the slowest read.
- `Remote.GetLevel` logs a failed read (any result other than `0` or `-3`, "no level available") at most once a minute.

```csharp
public sealed class Levels : IObservable<Single[]>, IDisposable
{
    public void AddChannel(Channel channel);

    public sealed class Channel
    {
        public LevelType LevelType { get; set; }
        public Int32 ChannelNumber { get; set; }
    }
}
```

Both pollers are created and disposed by `VoiceMeeterStateManager` on connect and disconnect.

### VoicemeeterClient

The `IDisposable` returned by `Remote.Initialize()`. Disposing it calls `Remote.Logout()`.

### Enums

```csharp
public enum RunVoicemeeterParam { None = 0, Voicemeeter = 1, VoicemeeterBanana = 2, VoicemeeterPotato = 3 }

public enum LevelType { PreFaderInput = 0, PostFaderInput = 1, PostMuteInput = 2, Output = 3 }

public enum LoginResponse { AlreadyLoggedIn = -2, NoClient = -1, Ok = 0, VoicemeeterNotRunning = 1 } // VBVMR_Login results
```

`VoicemeeterCommand` holds the command parameter names used by `Remote`: `Shutdown`, `Show`, `Restart`, `Eject`, `Reset`, `Save` and `Load` (`"Command.Shutdown"` and so on).

---

## Helper Classes

### VoiceMeeterHelper / VoiceMeeterConfiguration

Channel counts for the detected VoiceMeeter edition.

```csharp
VoiceMeeterHelper.GetHardwareInputCount()
VoiceMeeterHelper.GetVirtualInputCount()
VoiceMeeterHelper.GetStripACount()   // A (physical) buses
VoiceMeeterHelper.GetStripBCount()   // B (virtual) buses
VoiceMeeterHelper.GetBusCount()      // A + B buses
```

| Edition | Hardware inputs | Virtual inputs | A buses (`StripACount`) | B buses (`StripBCount`) | Buses (`TotalBusCount`) |
|---|---|---|---|---|---|
| Voicemeeter | 2 | 1 | 1 | 1 | 2 |
| Banana | 3 | 2 | 3 | 2 | 5 |
| Potato | 5 | 3 | 5 | 3 | 8 |

`VoiceMeeterHelper.Config` returns the `VoiceMeeterConfiguration` for `Remote.Version`, rebuilt when the version changes. `VoiceMeeterConfiguration` has `Version`, `HardwareInputCount`, `VirtualInputCount`, `StripACount`, `StripBCount`, `TotalStripCount`, `TotalBusCount` and `static FromVersion(RunVoicemeeterParam version)`, which throws for `None`.

Bus actions create one parameter per bus using `GetBusCount()`. `ChannelName` uses `StripACount` to tell A buses from B buses.

### AdjustmentLimits

Dial ranges for the per-channel adjustments, in dial steps: `GainMin`/`GainMax` (-60..12 dB), `EqGainMin`/`EqGainMax` (-12..12 dB), `KnobMin`/`KnobMax` (0..10, comp, gate, delay, reverb, FX), `PanMin`/`PanMax` with `PanScale` (-5..5 at scale 10 = -0.5..0.5), and `HardwarePanYMin`/`HardwarePanYMax` (0..10 at scale 10).

### LevelChannels

Maps strips and buses to level channel numbers, and builds and resolves the Level Display presets.

| Level type | Layout | Example (Potato) |
|---|---|---|
| Input (`PreFaderInput`, `PostFaderInput`, `PostMuteInput`) | 2 channels per hardware strip, then 8 per virtual strip | In 1 L = 0, VAIO L = 10, AUX L = 18 |
| `Output` | 8 channels per bus, A buses then B buses | A1 L = 0, A2 L = 8, B1 L = 40 |

```csharp
const String CustomPreset = "preset_custom"
sealed record Preset(String Id, String DisplayName, String Description)
sealed record Target(Int32[] ChannelNumbers, Boolean IsOutput)

static Int32 GetInputChannel(VoiceMeeterConfiguration config, Int32 stripIndex) // left channel; right is +1
static Int32 GetOutputChannel(Int32 busIndex)                                     // left channel; right is +1
static IEnumerable<Preset> GetPresets(VoiceMeeterConfiguration config)            // one stereo preset per strip and bus
static Target Resolve(VoiceMeeterConfiguration config, String presetId)           // [left, right] channels; null for custom or a missing strip/bus
```

### LevelMeterRenderer

Draws the Level Display: one vertical bar per channel, a 2 px grey baseline under each bar so a silent channel still shows, and the name above the bars. VoiceMeeter levels are linear (1.0 = 0 dB); bars use a -60 dB to 0 dB scale, because a linear bar squeezes normal speech (around -20 dB) into the bottom tenth.

```csharp
static Single LinearToDb(Single level)                    // silence → MinDb (-60)
static ColorZone GetColorZone(Single db)                  // Green, Yellow (≥ -20 dB), Red (≥ -10 dB)
static Single CalculateMeterFraction(Single db)           // -60..0 dB → 0..1
static Int32 CalculateBarHeight(Single fraction, Int32 maxHeight)
static Int32 CalculateBarWidth(Int32 totalWidth, Int32 channelCount)
static BitmapImage Render(Single[] levels, String name, Int32 width, Int32 height, BitmapColor backgroundColor, BitmapColor? barColor, BitmapColor nameColor)
```

The scale, zones and baseline follow the meter in the Streaming Assistant (OBS) plugin, which was tuned on a device.

### RateLimitedLog

Internal. Logs a repeating warning at most once per interval and adds the number of skipped warnings to the next one. Used once a minute for refresh failures in the state manager, exceptions from `Remote.IsParametersDirty()` and failed `Remote.GetLevel` reads. Level-poll stalls, slow level refreshes and slow Level Display redraws use it every 30 s.

```csharp
RateLimitedLog(TimeSpan interval)
void Warning(Exception ex, String message)
void Warning(String message)
```

### ChannelName

Builds the names shown for a strip or bus. See [Channel names](#channel-names).

```csharp
public sealed record ChannelName(String Id, String Kind, String Label)
{
    String GroupName { get; }  // "Physical Out · A1", "Physical In · In 1 · Mic"
    String ShortName { get; }  // "A1", "In 1 · Mic"
    static ChannelName Create(Boolean isStrip, Int32 channelIndex, String label);
}
```

### DrawingHelper

```csharp
BitmapImage DrawDefaultImage(String innerText, String outerText, SKColor brushColor, Int32 width = 80, Int32 height = 80)

BitmapImage DrawVolumeBar(
    PluginImageSize imageSize,
    BitmapColor backgroundColor,
    BitmapColor foregroundColor,
    Single currentValue,
    Int32 minValue,
    Int32 maxValue,
    Int32 scaleFactor,
    String cmd,
    String name = "",
    Boolean drawValue = true)
```

Also: `ReadImage`, `LoadBitmapBuilder`, `LoadBitmapImage`, `AddTextOutlined`.

### ColorHelper

```csharp
SKColor Inactive  // rgb(59, 75, 85)
SKColor Active    // rgb(82, 144, 112)
SKColor Danger    // rgb(196, 78, 61)
SKColor SelActive // rgb(203, 174, 130)
```

### PluginLog

```csharp
void Init(PluginLogFile pluginLogFile)
void Verbose(String text)   void Verbose(Exception ex, String text)
void Info(String text)      void Info(Exception ex, String text)
void Warning(String text)   void Warning(Exception ex, String text)
void Error(String text)     void Error(Exception ex, String text)
```

### PluginResources

Embedded resource access: `Init`, `GetFilesInFolder`, `FindFile`, `FindFiles`, `GetStream`, `ReadTextFile`, `ReadBinaryFile`, `ReadImage`, `ExtractFile`.

---

## Extension Methods

```csharp
// EnumExtensions
Int32 ToInt(this Enum value)
Boolean CompareInt(this Enum value, Int32 compareValue)

// ColorExtensions
BitmapColor ToBitmapColor(this SKColor color)

// PluginExtensions
void SetStatus(this Plugin plugin, PluginStatus status, ErrorCode errorCode = ErrorCode.None)
void ResetStatus(this Plugin plugin)
```

---

## Action Examples

### Toggle

```csharp
public class StripMuteCommand : BooleanBaseCommand
{
    public StripMuteCommand() : base(true, ColorHelper.Danger) =>
        this.CreateCommands(
            VoiceMeeterHelper.GetHardwareInputCount() + VoiceMeeterHelper.GetVirtualInputCount(),
            "Mute",
            0
        ).ConfigureAwait(false);
}
```

### Adjustment

```csharp
public class StripGainAdjustment : SingleBaseAdjustment
{
    public StripGainAdjustment() : base(true, true, AdjustmentLimits.GainMin, AdjustmentLimits.GainMax) =>
        this.CreateCommands(
            VoiceMeeterHelper.GetHardwareInputCount() + VoiceMeeterHelper.GetVirtualInputCount(),
            "Gain",
            0
        ).ConfigureAwait(false);
}
```

### Adjustment for virtual inputs only (offset)

```csharp
public class VirtualInputPanYAdjustment : SingleBaseAdjustment
{
    public VirtualInputPanYAdjustment() : base(true, true, AdjustmentLimits.PanMin, AdjustmentLimits.PanMax, AdjustmentLimits.PanScale) =>
        this.CreateCommands(
            VoiceMeeterHelper.GetVirtualInputCount(),
            "Pan_y",
            VoiceMeeterHelper.GetHardwareInputCount()
        ).ConfigureAwait(false);
}
```

### Simple command

```csharp
public class ShowCommand : SingleBaseCommand
{
    public ShowCommand() : base("Show", "Show VoiceMeeter", "Special", Remote.Show)
    {
    }
}
```

---

## Configuration

### LoupedeckPackage.yaml

```yaml
type: plugin4
name: VoiceMeeter
displayName: VoiceMeeter
description: Control your VoiceMeeter audio mixer with your Loupedeck device.
pluginFileName: VoiceMeeterPlugin.dll
version: X.Y.Z   # set by release-please
author: XeroxDev
copyright: Copyright © 2022-2024 Dominic Ris. All rights reserved.
pluginFolderWin: .
supportedDevices:
  - LoupedeckCtFamily
pluginCapabilities:
  - HasApplication
minimumLoupedeckVersion: 6.4.0
license: MIT
licenseUrl: https://opensource.org/licenses/MIT
supportPageUrl: https://x.xeroxdev.de/s/discord
homePageUrl: https://help.xeroxdev.de/en/loupedeck/voicemeeter/home
```

---

## Error Codes

```csharp
public enum ErrorCode : UInt16
{
    None,
    NotConnected = 100,
    NotInstalled,
    ChannelOutOfRange,
    ParameterError,
    ParameterNotFound,
    StructureMismatch,
}
```
