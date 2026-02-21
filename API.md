# API Reference

## Core Classes

### VoiceMeeterPlugin
Main plugin class that initializes the plugin.

```csharp
public class VoiceMeeterPlugin : Plugin
```

**Properties:**
- `UsesApplicationApiOnly` - Returns `true` (API-only plugin)
- `HasNoApplication` - Returns `true` (Universal plugin)

**Methods:**
- `Load()` - Called when plugin loads
- `Unload()` - Called when plugin unloads, logs out of VoiceMeeter

---

### VoiceMeeterApplication
Links the plugin to VoiceMeeter application.

```csharp
public class VoiceMeeterApplication : ClientApplication
```

**Methods:**
- `GetApplicationStatus()` - Returns `ClientApplicationStatus.Unknown`
- `IsProcessNameSupported(String processName)` - Checks if process is VoiceMeeter

---

## Base Classes

### SingleBaseCommand
Abstract base for simple button commands.

```csharp
public abstract class SingleBaseCommand(
    String actionName,
    String description,
    String groupName,
    Action action
) : PluginDynamicCommand
```

**Parameters:**
- `actionName` - Display name shown on device
- `description` - Description in configuration UI
- `groupName` - Group category name
- `action` - Action to execute when pressed

**Methods:**
- `GetCommandImage(String actionParameter, PluginImageSize imageSize)` - Returns button image
- `RunCommand(String actionParameter)` - Executes the action

---

### BooleanBaseCommand
Abstract base for toggle/state commands.

```csharp
public abstract class BooleanBaseCommand : PluginMultistateDynamicCommand
```

**Constructor:**
```csharp
public BooleanBaseCommand(
    Boolean isRealClass,
    Boolean isStrip,
    SKColor? activeColor = null,
    SKColor? inactiveColor = null
)
```

**Parameters:**
- `isRealClass` - Set to `true` for concrete implementations
- `isStrip` - `true` for Strip controls, `false` for Bus controls
- `activeColor` - Color when active (default: green)
- `inactiveColor` - Color when inactive (default: gray)

**Methods:**
- `CreateCommands(Int32 stripCount, String cmd, Int32 specialCount, Int32 offset, String displayName)` - Creates multi-action commands
- `CreateCommands(Int32 stripCount, String cmd, Int32 offset, String displayName)` - Creates single commands
- `RunCommand(String actionParameter)` - Toggles the state
- `GetCommandImage(String actionParameter, Int32 state, PluginImageSize imageSize)` - Returns state-based image

**States:**
- `Off` (0)
- `On` (1)

---

### SingleBaseAdjustment
Abstract base for dial/knob adjustments.

```csharp
public abstract class SingleBaseAdjustment : PluginDynamicAdjustment
```

**Constructor:**
```csharp
public SingleBaseAdjustment(
    Boolean hasReset,
    Boolean isRealClass,
    Boolean isStrip,
    Int32 minValue = 0,
    Int32 maxValue = 10,
    Int32 scaleFactor = 1
)
```

**Parameters:**
- `hasReset` - Enable reset functionality (press dial)
- `isRealClass` - Set to `true` for concrete implementations
- `isStrip` - `true` for Strip controls, `false` for Bus controls
- `minValue` - Minimum adjustment value
- `maxValue` - Maximum adjustment value
- `scaleFactor` - Multiplier for display values

**Methods:**
- `CreateCommands(Int32 stripCount, String cmd, Int32 offset, String displayName)` - Creates adjustment parameters
- `ApplyAdjustment(String actionParameter, Int32 diff)` - Applies dial rotation
- `RunCommand(String actionParameter)` - Resets to 0 (if hasReset enabled)
- `GetAdjustmentImage(String actionParameter, PluginImageSize imageSize)` - Returns volume bar image

---

## Services

### VoiceMeeterService
Singleton service managing VoiceMeeter connection and state.

```csharp
public class VoiceMeeterService
```

**Properties:**
- `Instance` - Singleton instance
- `Connected` - Connection status
- `Parameters` - Observable stream of parameter changes
- `Levels` - Observable stream of level changes

**Methods:**
- `StartService(ClientApplication app)` - Initializes service
- `StopService()` - Stops service

---

## Library Classes

### Remote
Static wrapper for VoiceMeeter Remote API.

```csharp
public static class Remote
```

**Methods:**

**Parameter Access:**
```csharp
Single GetParameter(String paramName)
String GetTextParameter(String paramName)
void SetParameter(String paramName, Single value)
```

**Level Access:**
```csharp
Single GetLevel(LevelType type, Int32 channel)
```

**Macro Commands:**
```csharp
void Show()           // Show VoiceMeeter window
void Shutdown()       // Close VoiceMeeter
void Restart()        // Restart audio engine
void Eject()          // Eject cassette
void Reset()          // Reset configuration
void Load(String path) // Load settings file
```

**Parameter Examples:**
- `Strip[0].Gain` - Strip 0 gain (-60 to 12 dB)
- `Strip[0].Mute` - Strip 0 mute (0 or 1)
- `Strip[0].Solo` - Strip 0 solo (0 or 1)
- `Strip[0].A1` - Strip 0 to Bus A1 (0 or 1)
- `Strip[0].Label` - Strip 0 name (text)
- `Bus[0].Gain` - Bus 0 gain
- `Bus[0].Mute` - Bus 0 mute

---

### Levels
Manages level meter monitoring.

```csharp
public class Levels
```

**Methods:**
```csharp
void AddChannel(Channel channel)
void RemoveChannel(Channel channel)
```

**Channel Structure:**
```csharp
public class Channel
{
    public LevelType LevelType { get; set; }
    public Int32 ChannelNumber { get; set; }
}
```

**LevelType Enum:**
- `PreFaderInputLevel` - Input level before fader
- `PostFaderInputLevel` - Input level after fader
- `PostMuteInputLevel` - Input level after mute
- `OutputLevel` - Output level

---

## Helper Classes

### DrawingHelper
Utility for creating button images.

```csharp
public static class DrawingHelper
```

**Methods:**
```csharp
BitmapImage DrawDefaultImage(
    String text,
    String subText,
    SKColor backgroundColor
)

BitmapImage DrawVolumeBar(
    PluginImageSize imageSize,
    BitmapColor backgroundColor,
    BitmapColor foregroundColor,
    Single value,
    Int32 minValue,
    Int32 maxValue,
    Int32 scaleFactor,
    String label,
    String name,
    Boolean showPercentage = true
)
```

---

### ColorHelper
Predefined colors for UI consistency.

```csharp
public static class ColorHelper
```

**Properties:**
```csharp
SKColor Active    // Green (#4CAF50)
SKColor Inactive  // Gray (#757575)
SKColor Danger    // Red (#F44336)
```

---

### PluginLog
Logging utility.

```csharp
public static class PluginLog
```

**Methods:**
```csharp
void Init(IPluginLog log)
void Info(String message)
void Warning(String message)
void Error(String message)
void Error(Exception ex, String message)
```

---

## Action Examples

### Strip Mute Command
```csharp
public class StripMuteCommand : BooleanBaseCommand
{
    public StripMuteCommand() : base(true, true)
    {
        this.CreateCommands(8, "Mute", 0).Wait();
    }
}
```

### Strip Gain Adjustment
```csharp
public class StripGainAdjustment : SingleBaseAdjustment
{
    public StripGainAdjustment() : base(true, true, true, -600, 120, 10)
    {
        this.CreateCommands(8, "Gain", 0).Wait();
    }
}
```

### Simple Command
```csharp
public class ShowCommand : SingleBaseCommand
{
    public ShowCommand() : base(
        "Show",
        "Show VoiceMeeter window",
        "Special",
        Remote.Show
    ) { }
}
```

---

## Extension Methods

### EnumExtensions
```csharp
Int32 ToInt(this Enum value)
Boolean CompareInt(this Enum value, Int32 compare)
```

### ColorExtensions
```csharp
BitmapColor ToBitmapColor(this SKColor color)
```

---

## Configuration

### LoupedeckPackage.yaml
Plugin metadata configuration.

```yaml
type: plugin4
name: VoiceMeeter
displayName: VoiceMeeter
description: Control your VoiceMeeter audio mixer
pluginFileName: VoiceMeeterPlugin.dll
version: 4.2.2
author: XeroxDev
copyright: Copyright © 2022-2024 Dominic Ris
pluginFolderWin: .
supportedDevices:
  - LoupedeckCtFamily
pluginCapabilities:
  - HasApplication
minimumLoupedeckVersion: 6.0.0
license: MIT
```

---

## Error Codes

### ErrorCode Enum
```csharp
public enum ErrorCode
{
    Ok = 0,
    NotInitialized = -1,
    NotInstalled = -2,
    StructureMismatch = -3,
    UnknownParameter = -5
}
```
