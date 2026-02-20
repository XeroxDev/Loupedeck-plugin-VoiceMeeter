# Developer Documentation

## Table of Contents
- [Architecture Overview](#architecture-overview)
- [Project Structure](#project-structure)
- [Building the Plugin](#building-the-plugin)
- [Development Setup](#development-setup)
- [Plugin Components](#plugin-components)
- [Testing](#testing)
- [Packaging](#packaging)

## Architecture Overview

This plugin integrates Loupedeck hardware controllers with VoiceMeeter audio mixing software using:
- **Loupedeck Plugin API** - Provides device integration
- **VoiceMeeter Remote API** - Controls VoiceMeeter application
- **Reactive Extensions** - Handles real-time parameter updates

### Key Design Patterns
- **Base Class Pattern** - Abstract base classes for commands and adjustments
- **Service Pattern** - VoiceMeeterService manages connection and state
- **Observer Pattern** - Reactive streams for parameter changes

## Project Structure

```
src/VoiceMeeterPlugin/
├── Actions/              # User-facing actions
│   ├── Bases/           # Abstract base classes
│   │   ├── BooleanBaseCommand.cs
│   │   ├── SingleBaseAdjustment.cs
│   │   └── SingleBaseCommand.cs
│   └── *.cs             # Concrete action implementations
├── Enums/               # Enumeration types
├── Extensions/          # Extension methods
├── Helpers/             # Utility classes
├── Library/             # VoiceMeeter API wrapper
│   └── Voicemeeter/
├── Resources/           # Images and assets
├── Services/            # Background services
├── metadata/            # Plugin metadata
├── VoiceMeeterApplication.cs
└── VoiceMeeterPlugin.cs
```

## Building the Plugin

### Prerequisites
- .NET 8.0 SDK
- Loupedeck software installed
- VoiceMeeter installed (for testing)

### Build Commands
```bash
# Restore dependencies
dotnet restore src/VoiceMeeterPlugin/VoiceMeeterPlugin.csproj

# Build
dotnet build src/VoiceMeeterPlugin/VoiceMeeterPlugin.csproj

# Build output location
src/bin/Debug/
```

### Post-Build
The project automatically creates a `.link` file in the Loupedeck plugins directory pointing to the build output for hot-reload during development.

## Development Setup

1. **Clone the repository**
   ```bash
   git clone https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter.git
   cd Loupedeck-plugin-VoiceMeeter
   ```

2. **Open in IDE**
   ```bash
   # Visual Studio
   start src/VoiceMeeterPlugin.sln
   
   # VS Code
   code .
   ```

3. **Build and test**
   - Build the project
   - Restart Loupedeck service to load plugin
   - Check logs: `%LocalAppData%\Logi\LogiPluginService\Logs\`

## Plugin Components

### Base Classes

#### SingleBaseCommand
Abstract base for simple button commands.
```csharp
public abstract class SingleBaseCommand(
    String actionName, 
    String description, 
    String groupName, 
    Action action
) : PluginDynamicCommand
```

#### BooleanBaseCommand
Abstract base for toggle/state commands (mute, solo, etc.).
```csharp
public abstract class BooleanBaseCommand : PluginMultistateDynamicCommand
```

#### SingleBaseAdjustment
Abstract base for dial/knob adjustments (volume, gain, etc.).
```csharp
public abstract class SingleBaseAdjustment : PluginDynamicAdjustment
```

### Creating New Actions

**Example: New Command**
```csharp
public class MyCommand : SingleBaseCommand
{
    public MyCommand() : base(
        "My Action",           // Display name
        "Does something cool", // Description
        "Special",            // Group name
        () => Remote.DoSomething()
    ) { }
}
```

**Example: New Adjustment**
```csharp
public class MyAdjustment : SingleBaseAdjustment
{
    public MyAdjustment() : base(
        hasReset: true,
        isRealClass: true,
        isStrip: true,
        minValue: 0,
        maxValue: 100
    )
    {
        this.CreateCommands(8, "MyParam", 0, "My Control").Wait();
    }
}
```

### VoiceMeeter Integration

The `Remote` class provides VoiceMeeter API access:
```csharp
// Get parameter
var value = Remote.GetParameter("Strip[0].Gain");

// Set parameter
Remote.SetParameter("Strip[0].Mute", 1);

// Get text parameter
var name = Remote.GetTextParameter("Strip[0].Label");

// Execute macro
Remote.Load("path/to/settings.xml");
```

## Testing

### Manual Testing
1. Build the plugin
2. Restart Loupedeck service
3. Open Loupedeck configuration
4. Add plugin actions to device
5. Test with VoiceMeeter running

### Debugging
- Check logs in `%LocalAppData%\Logi\LogiPluginService\Logs\`
- Use `PluginLog.Info()`, `PluginLog.Warning()`, `PluginLog.Error()`
- Attach debugger to `DotNet8PluginHost.exe`

### Common Issues
- **Plugin not loading**: Check for compilation errors
- **Actions not appearing**: Ensure classes are public and not abstract
- **VoiceMeeter not responding**: Verify VoiceMeeter is running

## Packaging

### Create Release Package
```bash
# Using Loupedeck tool
cd "C:\Program Files\Logi\LogiPluginService"
LogiPluginTool.exe pack "path\to\src\bin\Debug" "path\to\output.lplug4"
```

### Install Package
```bash
LogiPluginTool.exe install "path\to\VoiceMeeterPlugin.lplug4"
```

### Verify Package
```bash
LogiPluginTool.exe verify "path\to\VoiceMeeterPlugin.lplug4"
```

## Supported Devices

Currently supports:
- Loupedeck CT Family

To add more devices, update `metadata/LoupedeckPackage.yaml`:
```yaml
supportedDevices:
  - LoupedeckCtFamily
  - Loupedeck30           # Loupedeck Live
  - Loupedeck50           # Loupedeck Live S
  - LoupedeckExtendedFamily  # Logitech MX Creative Console
```

## Contributing

### Commit Convention
This project uses [Conventional Commits](https://www.conventionalcommits.org/):
```
feat: add new strip control
fix: resolve mute button state issue
docs: update API documentation
chore: update dependencies
```

### Pull Request Process
1. Fork the repository
2. Create feature branch
3. Make changes following conventions
4. Test thoroughly
5. Submit PR with clear description

## Resources

- [Loupedeck Plugin API Documentation](https://developer.loupedeck.com/)
- [VoiceMeeter API Documentation](https://voicemeeter.com/developer.htm)
- [Project Issues](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues)
- [Discord Support](https://s.tswi.me/discord)
