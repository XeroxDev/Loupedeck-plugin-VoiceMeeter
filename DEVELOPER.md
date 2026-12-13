# Developer Documentation

## Table of Contents

- [Architecture Overview](#architecture-overview)
- [Project Structure](#project-structure)
- [Building the Plugin](#building-the-plugin)
- [Development Setup](#development-setup)
- [Plugin Components](#plugin-components)
- [Testing](#testing)
- [Packaging](#packaging)
- [Releasing](#releasing)
- [Continuous integration](#continuous-integration)

For class-level details, see [API.md](API.md). For the VoiceMeeter Remote API itself (DLL functions and parameter names), see [VOICEMEETER_REMOTE_API.md](VOICEMEETER_REMOTE_API.md).

## Architecture Overview

This plugin connects Loupedeck devices to VoiceMeeter using:

- **Loupedeck Plugin API** - Device integration (actions, adjustments, images)
- **VoiceMeeter Remote API** - Reads and writes VoiceMeeter parameters through `VoicemeeterRemote64.dll`
- **Reactive Extensions** - Timers for the parameter and level pollers

### How it fits together

```
VoiceMeeterApplication ──StartService──▶ VoiceMeeterService ──▶ VoiceMeeterStateManager
                                                                  │  connection + reconnect loop
                                                                  │  Parameters poller (50 ms)
                                                                  │  Levels poller (75 ms)
                                                                  │  cached snapshots + images
                                                                  ▼
             Actions (BooleanBaseCommand, SingleBaseAdjustment, RawCommand, …)
             register bindings ─▶ subscribe ─▶ read cached state/images
```

1. **Startup** - `VoiceMeeterApplication`'s constructor calls `VoiceMeeterService.Instance.StartService(this)`. The state manager makes one connection attempt and then starts a background reconnect loop. It does not launch VoiceMeeter.
2. **Polling** - While connected, the `Parameters` poller checks `IsParametersDirty()` every 50 ms, and the `Levels` poller reads every registered level channel every 75 ms. When something changed, the state manager re-reads its bound parameters (each channel label once per pass), updates its cache, re-renders images for changed entries and notifies subscribers. If `IsParametersDirty()` throws, the poll counts as a failure, so repeated exceptions lead to a reconnect instead of frozen buttons.
3. **Actions** - Each action creates a *binding* for every parameter it shows, registers it with the state manager and subscribes for changes. Drawing and display names come from the cache, so actions don't call VoiceMeeter on redraw. When the user presses a button or turns a dial, the action writes to VoiceMeeter and updates the cache immediately.
4. **Reconnect** - If polling fails 3 times in a row (failures in the first 5 s after connecting are ignored), or a refresh throws while VoiceMeeter is unreachable, the session is dropped. The reconnect loop retries after 1 s, doubling up to 10 s, and only resets the wait after a session that lasted at least 10 s. Actions keep their bindings and update when the connection returns. If there is still no connection 3 s after a disconnect, or 3 s after startup, every button shows the "VM offline" placeholder until VoiceMeeter is back (`OfflineIndicator`).
5. **Shutdown** - `VoiceMeeterPlugin.Unload()` calls `StopService()`, which stops reconnecting, disposes the pollers and clears all cached state.

### Key design patterns

- **Base classes** - `SingleBaseCommand`, `BooleanBaseCommand` and `SingleBaseAdjustment` cover most actions
- **Singleton service** - `VoiceMeeterService.Instance` owns one `VoiceMeeterStateManager`
- **Central state cache** - Actions observe cached snapshots rather than polling VoiceMeeter themselves

## Project Structure

```
scripts/
└── build-package-verify.ps1   # Release build + pack + verify
src/
├── Directory.Build.props      # Output paths (bin/ and obj/ at repo root)
├── VoiceMeeterPlugin.sln
└── VoiceMeeterPlugin/
    ├── Actions/               # User-facing actions
    │   ├── Bases/             # Abstract base classes
    │   │   ├── BooleanBaseCommand.cs
    │   │   ├── SingleBaseAdjustment.cs
    │   │   └── SingleBaseCommand.cs
    │   └── *.cs               # Concrete actions
    ├── Enums/                 # ErrorCode
    ├── Extensions/            # Extension methods
    ├── Helpers/               # Drawing, colours, logging, channel counts and names, redraw and offline timing
    ├── Library/Voicemeeter/   # VoiceMeeter Remote API wrapper and pollers
    ├── Properties/            # launchSettings.json (debug profile)
    ├── Services/
    │   ├── VoiceMeeterService.cs
    │   └── VoiceMeeterStateManager.cs
    ├── metadata/              # LoupedeckPackage.yaml
    ├── VoiceMeeterApplication.cs
    └── VoiceMeeterPlugin.cs
tests/
└── VoiceMeeterPlugin.Tests/   # xunit.v3 tests of the SDK-free helpers (see Testing)
```

## Building the Plugin

### Prerequisites

- .NET 10 SDK (pinned in `global.json`); the plugin targets .NET 10, like Logi Plugin Service
- Logi Options+ / Loupedeck software (Logi Plugin Service)
- VoiceMeeter (Standard, Banana or Potato) for testing

### Build commands

```bash
dotnet build src/VoiceMeeterPlugin/VoiceMeeterPlugin.csproj
```

Output goes to `bin/Debug/` (or `bin/Release/`) at the repository root. `Directory.Build.props` resolves these paths from its own location, so building the project directly works the same as building the solution.

Both the plugin and the test project treat warnings as errors, so a new compiler warning fails the build. The test project also runs the .NET analysers (`latest-recommended`) and code style checks.

To build without pointing Logi Plugin Service at your output, as CI does, pass a scratch folder for the `.link` file: `dotnet build src/VoiceMeeterPlugin.sln "-p:PluginDir=<scratch-dir>/pluginlink/"`.

### Post-build

The build:

- Creates the Logi plugin directory if it doesn't exist
- Writes `VoiceMeeterPlugin.link` there, containing the absolute path of the build output, so the plugin service loads your build
- Copies `metadata/` into the output

## Development Setup

1. **Clone the repository**

   ```bash
   git clone https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter.git
   cd Loupedeck-plugin-VoiceMeeter
   ```

2. **Open in an IDE**

   ```bash
   # Visual Studio
   start src/VoiceMeeterPlugin.sln

   # VS Code
   code .
   ```

3. **Build and test**
   - Build the project
   - Run the automated tests: `dotnet test --project tests/VoiceMeeterPlugin.Tests`
   - Restart the Logi Plugin Service to load the plugin
   - Check logs in `%LocalAppData%\Logi\LogiPluginService\Logs\`

## Plugin Components

### Base classes

| Class | Use for | Constructor |
|---|---|---|
| `SingleBaseCommand` | Push buttons that run one action | `(actionName, description, groupName, action)` |
| `BooleanBaseCommand` | On/off toggles per strip or bus | `(isStrip, activeColor?, inactiveColor?)` |
| `SingleBaseAdjustment` | Dials per strip or bus | `(hasRestart, isStrip, minValue = 0, maxValue = 10, scaleFactor = 1)` |

Toggles and adjustments call `CreateCommands(...)` in their constructor. It waits for the connection without blocking, then creates one parameter per channel.

Actions are grouped in the action list by channel, named by `Helpers/ChannelName` after VoiceMeeter's own channel names (`In 1`, `VAIO`, `A1`, `B1`, …) and type, plus the user's label if there is one, e.g. `Physical Out · A1` or `Physical In · In 1 · Mic`. See [API.md](API.md#channel-names).

### Creating new actions

#### Push button

```csharp
public class MyCommand : SingleBaseCommand
{
    public MyCommand() : base(
        "My Action",           // Display name
        "Does something",      // Description
        "Special",             // Group name
        Remote.Show            // Action to run
    )
    {
    }
}
```

#### Toggle for every strip

```csharp
public class MyToggleCommand : BooleanBaseCommand
{
    public MyToggleCommand() : base(isStrip: true) =>
        this.CreateCommands(
            VoiceMeeterHelper.GetHardwareInputCount() + VoiceMeeterHelper.GetVirtualInputCount(),
            "Mono",   // Strip[n].Mono
            0         // offset: first channel index
        ).ConfigureAwait(false);
}
```

#### Dial for hardware inputs

```csharp
public class MyAdjustment : SingleBaseAdjustment
{
    public MyAdjustment() : base(
        hasRestart: true,
        isStrip: true,
        minValue: 0,
        maxValue: 100,
        scaleFactor: 10   // VoiceMeeter value = dial value / 10
    ) =>
        this.CreateCommands(VoiceMeeterHelper.GetHardwareInputCount(), "Comp", 0, "Compressor")
            .ConfigureAwait(false);
}
```

Use `offset` to start at a later channel, for example `VoiceMeeterHelper.GetHardwareInputCount()` to cover only the virtual inputs.

### Reading and writing VoiceMeeter directly

Actions normally go through the state manager. For one-off calls, `Remote` gives direct access:

```csharp
var value = Remote.GetParameter("Strip[0].Gain");
Remote.SetParameter("Strip[0].Mute", 1);
var name = Remote.GetTextParameter("Strip[0].Label");
Remote.SetParameters("Strip[0].Mute = 1; Bus[0].Mono = 0");  // script
Remote.Load(@"C:\path\to\settings.xml");
```

If you write directly, the state manager will pick up the change on its next poll (within ~50 ms).

For every parameter name, the DLL functions and the script syntax, see [VOICEMEETER_REMOTE_API.md](VOICEMEETER_REMOTE_API.md).

## Testing

### Automated tests

```bash
dotnet test --project tests/VoiceMeeterPlugin.Tests
```

The test project (xunit.v3, on Microsoft.Testing.Platform as set in `global.json`) compiles the plugin's SDK-free source files directly instead of referencing the plugin project, whose post-build step reloads the plugin in Logi Plugin Service. To test another class, link its file in `VoiceMeeterPlugin.Tests.csproj`; keep logic that needs testing out of the actions and drawing code. Timing is tested without waiting: classes take a `TimeProvider` (the tests' `ManualTimeProvider`) or an Rx `IScheduler` (`HistoricalScheduler`). Building the tests needs `PluginApi.dll`, which Logi Options+ installs.

### Manual testing

1. Build the plugin
2. Restart the Logi Plugin Service
3. Add actions to the device
4. Test with VoiceMeeter running

### Connection scenarios to check

- Plugin starts before VoiceMeeter - actions should appear once VoiceMeeter starts
- VoiceMeeter is closed and reopened while the plugin is running - after about 3 s every button shows "VM offline"; buttons show their state again after reconnect (up to ~10 s)
- VoiceMeeter's Restart Audio Engine - buttons keep their state; the log shows no `VM offline:` line unless the reconnect took longer than 3 s
- VoiceMeeter is not running for several minutes - the log should show one `VM reconnect loop: Voicemeeter unavailable` line, then one every 5 minutes, not a line per attempt
- A channel is renamed in VoiceMeeter - the button's second line updates on the next refresh; the action-list group updates after the plugin reloads
- Switching VoiceMeeter edition (Banana/Potato) - on reconnect the log shows `VM detect: running edition is …` and channel names and Level Display presets follow the new edition; the per-channel actions keep their counts until the plugin service restarts
- Level Display - both bars should move with the audio and match the left and right meters in VoiceMeeter; check a strip preset, a virtual input preset (VAIO/AUX), a bus preset (A2 or B1) and a button saved with an old Left/Right preset

### Debugging

- Logs: `%LocalAppData%\Logi\LogiPluginService\Logs\`. Connection events are logged with `VM connect:`, `VM login:`, `VM reconnect loop:`, `VM disconnect:` and `VM sync:` prefixes. Repeated failures are rate limited, so a quiet log while VoiceMeeter is closed is expected.
- Use `PluginLog.Verbose/Info/Warning/Error`
- Start `LogiPluginService.exe` under the debugger with the "Logi Plugin Service" profile in `Properties/launchSettings.json`, or attach to the running plugin host process

### Common issues

- **Plugin not loading** - Check the build and that the `.link` file points at your output folder
- **Actions not appearing** - Classes must be `public` and not `abstract`. Per-channel actions only appear after the first successful connection to VoiceMeeter.
- **Buttons not updating** - Check the logs for disconnect/reconnect messages

## Packaging

### Scripted (recommended)

```powershell
./scripts/build-package-verify.ps1
```

Builds Release, packs `bin/Release` into `artifacts/VoiceMeeterPlugin-<version>.lplug4` and verifies it. Requires `logiplugintool` installed as a .NET tool (`%USERPROFILE%\.dotnet\tools\logiplugintool.exe`). The version is read from `<Version>` in the `.csproj`.

### Manual

```bash
logiplugintool pack bin/Release VoiceMeeterPlugin.lplug4
logiplugintool verify VoiceMeeterPlugin.lplug4
logiplugintool install VoiceMeeterPlugin.lplug4
```

### Versioning

The version appears in three places, which must match:

- `src/VoiceMeeterPlugin/VoiceMeeterPlugin.csproj` (`AssemblyVersion`, `FileVersion`, `Version`, `PackageVersion`, between the `x-release-please` markers)
- `src/VoiceMeeterPlugin/metadata/LoupedeckPackage.yaml` (`version`, on the line marked `# x-release-please-version`)
- `.release-please-manifest.json`

Don't change them by hand: release-please does it (see [Releasing](#releasing)).

## Releasing

Releases come from the **Release** workflow (`.github/workflows/release.yml`):

1. On every push to `main`, release-please updates a release PR from the Conventional Commits since the last release. The PR bumps the version in all three places above and adds the new section to `CHANGELOG.md`, which is generated (and left out of the Markdown lint).
2. Review the PR and merge it. release-please then creates the `vX.Y.Z` tag and a **draft** GitHub release whose notes are that changelog section.
3. The same workflow run waits until Build and test and CodeQL have passed on the merged commit, checks the versions match the tag, builds and verifies `VoiceMeeterPlugin-X.Y.Z.lplug4` and attaches it to the draft. The build job has no write access; only the job that attaches the package does.
4. Download the package from the draft, install it (`logiplugintool install` or double-click) and try it on a device.
5. Publish the draft on GitHub.

If a run fails after the tag exists for a reason outside the code (a flaky check, a runner or download failure), re-run the failed CI, then run the Release workflow by hand (**Actions > Release > Run workflow**) with the tag. It only builds the tagged commit, and only for a draft release, so it never touches a published one. If the tagged commit itself is broken, delete the draft and its tag and fix it on `main`; the fix goes out in the next release PR.

The release PR is opened with the workflow's own token, so GitHub doesn't run CI on it; the gate in step 3 covers that. release-please needs **Settings > Actions > General > Allow GitHub Actions to create and approve pull requests** turned on.

## Continuous integration

Every push to `main` and every pull request runs these GitHub Actions workflows:

- **Build and test** (`build.yml`) - Installs Logi Options+ on the runner for `PluginApi.dll` (checking its Logitech signature), builds Release, runs the tests, fails on NuGet packages with known vulnerabilities (plugin and tests), then packs and verifies the `.lplug4` and uploads it as a build artifact. It also fails if `PluginApi.dll` or `SkiaSharp.dll` ends up in the package: Logi Plugin Service supplies them at runtime.
- **CodeQL** (`codeql.yml`) - Security and quality scan of the C# code and the workflows, also run weekly.
- **Release** (`release.yml`, pushes to `main` only) - release-please, then the package build for each new release (see [Releasing](#releasing)).
- **Secret scan** (`secret-scan.yml`) - Scans the whole git history with gitleaks, so a secret committed with the hooks skipped still fails CI. The gitleaks binary is pinned and checked against its SHA-256; Dependabot doesn't update it, so bump `GITLEAKS_VERSION` and `GITLEAKS_SHA256` together.
- **Markdown Lint** (`markdown-lint.yml`) - `rumdl check .` with the rules in `.markdownlint.json`. Run `rumdl fmt .` locally to fix most findings.

Dependabot (`.github/dependabot.yml`) opens update PRs for NuGet packages (plugin and tests) and LogiPluginTool weekly, and for the workflows' actions monthly. Actions are pinned to commit SHAs. LogiPluginTool is pinned in `dotnet-tools.json`: run `dotnet tool restore`, then `dotnet logiplugintool ...`.

## Supported Devices

Currently supports:

- Loupedeck CT family

To add more devices, update `metadata/LoupedeckPackage.yaml`:

```yaml
supportedDevices:
  - LoupedeckCtFamily
  - Loupedeck30           # Loupedeck Live
  - Loupedeck50           # Loupedeck Live S
  - LoupedeckExtendedFamily  # Logitech MX Creative Console
```

## Contributing

### Commit convention

This project uses [Conventional Commits](https://www.conventionalcommits.org/):

```
feat: add new strip control
fix: resolve mute button state issue
docs: update API documentation
chore: update dependencies
```

### Pull request process

1. Fork the repository
2. Create a feature branch
3. Make changes following the conventions
4. Test, including the connection scenarios above
5. Submit a PR with a clear description

## Resources

- [Loupedeck Plugin API Documentation](https://developer.loupedeck.com/)
- [VoiceMeeter API Documentation](https://voicemeeter.com/developer.htm)
- [Project Issues](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues)
- [Discord Support](https://x.xeroxdev.de/s/discord)
