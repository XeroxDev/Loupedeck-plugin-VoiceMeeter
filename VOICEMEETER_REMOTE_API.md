# VoiceMeeter Remote API Reference

This is a reference for the VoiceMeeter Remote API that the plugin talks to: the functions `VoicemeeterRemote64.dll` exports, and the parameter names you can pass to the `Get`/`Set` calls and to scripts. It covers more than the plugin uses today. For the plugin's own wrapper (`Remote`, `RemoteWrapper`), see [API.md](API.md#remote).

VB-Audio's official documentation is the *VoicemeeterRemoteAPI.pdf* in the SDK download on the [developer page](https://voicemeeter.com/developer.htm).

## Contents

- [How this was gathered](#how-this-was-gathered)
- [DLL functions](#dll-functions)
- [Strip and bus numbering](#strip-and-bus-numbering)
- [Level channels](#level-channels)
- [Script syntax](#script-syntax)
- [Parameters](#parameters)
  - [Strip](#strip)
  - [Bus](#bus)
  - [Command](#command)
  - [Fx](#fx)
  - [Patch](#patch)
  - [Option](#option)
  - [Recorder](#recorder)
  - [VBAN](#vban)
- [Gotchas](#gotchas)
- [What the plugin wraps](#what-the-plugin-wraps)
- [Re-running the probe](#re-running-the-probe)

## How this was gathered

Gathered on 2026-10-10 against **VoiceMeeter Potato 3.1.2.2** (64-bit Remote DLL), from three sources:

1. **DLL exports** - the `VBVMR_*` names in `C:\Program Files (x86)\VB\Voicemeeter\VoicemeeterRemote64.dll`.
2. **Engine binary** - `voicemeeter8x64.exe` contains script templates (e.g. `Strip[%i].Limit = %0.2f;`) that it uses to copy settings as script. These confirm parameter names and whether a value is an integer (`%i`) or a float (`%0.2f`).
3. **Live probe** - a read-only script logged into the running engine, called `VBVMR_GetParameterFloat` and `VBVMR_GetParameterStringW` on 464 candidate names, and logged out. It never wrote anything. See [Re-running the probe](#re-running-the-probe).

Value ranges come from VB-Audio's documentation, not from the probe.

**Probe column key** (used in the parameter tables):

| Mark | `Get` result | Meaning |
|---|---|---|
| R | 0 | Readable |
| W | -1 | The engine knows the name, but it can't be read (write-only) |
| ✗ | -3 | Unknown parameter |
| – | not probed | Action commands can't be checked without running them. These come from the documentation. |

**A 0 result doesn't prove a name is right.** The parser accepts close matches; see [Gotchas](#gotchas).

## DLL functions

The DLL exports 30 functions, all `long __stdcall`. They share these return codes:

| Code | Meaning |
|---|---|
| 0 | OK |
| -1 | Error (also returned for write-only parameters on `Get`) |
| -2 | No server (VoiceMeeter isn't running, or you aren't logged in) |
| -3 | Unknown parameter |
| -5 | Structure mismatch |

### Session

| Function | Parameters | Notes |
|---|---|---|
| `VBVMR_Login` | – | 0 = OK. 1 = OK, but VoiceMeeter isn't running. Negative = error. |
| `VBVMR_Logout` | – | |
| `VBVMR_RunVoicemeeter` | `long type` | 1 Basic, 2 Banana, 3 Potato. 4, 5 and 6 are the same editions as x64 builds. |
| `VBVMR_GetVoicemeeterType` | `long* type` | 1 Basic, 2 Banana, 3 Potato |
| `VBVMR_GetVoicemeeterVersion` | `long* version` | Packed bytes: `v1 = (v >> 24) & 0xFF`, then `>> 16`, `>> 8` and `& 0xFF`. It returned 3.1.2.2 here. |

### Parameters

| Function | Parameters | Notes |
|---|---|---|
| `VBVMR_IsParametersDirty` | – | Returns 1 if parameters changed since the last call, 0 if not. Poll it from one thread only. |
| `VBVMR_GetParameterFloat` | `char* name, float* value` | |
| `VBVMR_GetParameterStringA` | `char* name, char* value` | Buffer of 512 chars |
| `VBVMR_GetParameterStringW` | `char* name, unsigned short* value` | The name is ANSI; the value is UTF-16 (512 chars) |
| `VBVMR_SetParameterFloat` | `char* name, float value` | |
| `VBVMR_SetParameterStringA` | `char* name, char* value` | |
| `VBVMR_SetParameterStringW` | `char* name, unsigned short* value` | |
| `VBVMR_SetParameters` | `char* script` | Runs a multi-statement script, see [Script syntax](#script-syntax) |
| `VBVMR_SetParametersW` | `unsigned short* script` | UTF-16 version |

### Levels

| Function | Parameters | Notes |
|---|---|---|
| `VBVMR_GetLevel` | `long type, long channel, float* value` | `type`: 0 pre-fader input, 1 post-fader input, 2 post-mute input, 3 output. The value is linear (1.0 = 0 dBFS). See [Level channels](#level-channels). |

### Devices

| Function | Parameters | Notes |
|---|---|---|
| `VBVMR_Input_GetDeviceNumber` | – | Returns the number of input devices (18 on the probe machine) |
| `VBVMR_Output_GetDeviceNumber` | – | Returns the number of output devices (30 on the probe machine) |
| `VBVMR_Input_GetDeviceDescA` / `W` | `long index, long* type, char* name, char* hardwareId` | `type`: 1 MME, 3 WDM, 4 KS, 5 ASIO. The W version uses `unsigned short*` strings. |
| `VBVMR_Output_GetDeviceDescA` / `W` | same as input | |

The names returned here are what `Strip[i].Device.wdm = "..."` (and the other driver types) expect.

### MIDI

| Function | Parameters | Notes |
|---|---|---|
| `VBVMR_GetMidiMessage` | `unsigned char* buffer, long maxBytes` | Returns the number of bytes read, or a negative error code. Reads the MIDI input that VoiceMeeter has open. |
| `VBVMR_SendMidiMessage` | `unsigned char* buffer, long nBytes` | Sends to VoiceMeeter's MIDI output device |

### Macro Buttons

These control the separate MacroButtons app. They are not part of the `Command.Button[...]` script parameters.

| Function | Parameters | Notes |
|---|---|---|
| `VBVMR_MacroButton_IsDirty` | – | Returns 1 if any button changed |
| `VBVMR_MacroButton_GetStatus` | `long button, float* value, long bitmode` | `button` is 0–79. `bitmode`: 0 = push state, 2 = stateful (toggle) state, 3 = trigger state. |
| `VBVMR_MacroButton_SetStatus` | `long button, float value, long bitmode` | Same `bitmode` values |

### Audio callback

These functions let a client process VoiceMeeter's audio buffers directly.

| Function | Parameters | Notes |
|---|---|---|
| `VBVMR_AudioCallbackRegister` | `long mode, callback, void* user, char clientName[64]` | `mode`: 1 input insert, 2 output insert, 4 main (all I/O) |
| `VBVMR_AudioCallbackStart` | – | |
| `VBVMR_AudioCallbackStop` | – | |
| `VBVMR_AudioCallbackUnregister` | – | |

## Strip and bus numbering

Strips and buses are numbered from 0. A strip index from a later edition returns -3 on an earlier one.

| Edition | `Strip[i]` | `Bus[i]` |
|---|---|---|
| Basic | 0–1 hardware, 2 virtual | 0 = A1, 1 = B1 |
| Banana | 0–2 hardware, 3–4 virtual | 0–2 = A1–A3, 3–4 = B1–B2 |
| Potato | 0–4 hardware, 5–7 virtual | 0–4 = A1–A5, 5–7 = B1–B3 |

On Potato, the probe confirmed that `Strip[0-7]` and `Bus[0-7]` exist and that index 8 returns -3.

## Level channels

Channels for `VBVMR_GetLevel`. This matches `Helpers/LevelChannels`.

- **Input (types 0–2):** two channels per hardware strip, then eight per virtual strip. On Potato that is 5 × 2 + 3 × 8 = 34 channels: strip 0 = channels 0–1, ..., strip 4 = 8–9, strip 5 = 10–17, strip 6 = 18–25, strip 7 = 26–33.
- **Output (type 3):** eight channels per bus. On Potato that is 8 × 8 = 64 channels; bus `n` starts at channel `n × 8`.

## Script syntax

`VBVMR_SetParameters` / `SetParametersW` take a script of one or more statements:

```
Strip[0].Mute = 1; Strip[1].Gain = -6.5
Bus[0].Mono = 0
Strip[0].Label = "Mic"
Strip[5].FadeTo = (-10.0, 500)
Strip[0].AppGain = ("Spotify", 0.5)
```

- Each statement is `Parameter = value`.
- Separate statements with `;`, `,` or a new line.
- Put string values in double quotes.
- Tuple values (`FadeTo`, `FadeBy`, `AppGain`, `AppMute`) go in parentheses.
- The whole script is applied in one call, so it's faster than many `SetParameterFloat` calls.

The plugin's Raw Command also splits on commas itself, so values containing commas don't work there (see [README](README.md#52-raw-command-scripts)).

## Parameters

`[i]` is a strip or bus index from [Strip and bus numbering](#strip-and-bus-numbering).

### Strip

`Strip[i].<parameter>`

#### Basic controls

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Mute` | 0/1 | R | |
| `Solo` | 0/1 | R | |
| `Mono` | 0/1 | R | |
| `MC` | 0/1 | R | Mute center (virtual strips) |
| `Karaoke` | 0–4 | R | |
| `Gain` | -60 to +12 dB | R | |
| `GainLayer[0-7]` | -60 to +12 dB | R | Gain into each bus (Potato) |
| `Limit` | -40 to +12 dB | R | |
| `Label` | string | R | String `Get` only. `GetParameterFloat` returns -1. |
| `VAIO` | 0/1 | R | |
| `A1`–`A5`, `B1`–`B3` | 0/1 | R | Bus routing. Banana has A1–A3 and B1–B2; Basic has A1 and B1. |

#### Panels

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Pan_x`, `Pan_y` | -0.5 to 0.5, 0 to 1 | R | The binary sets both in one script line |
| `Color_x`, `Color_y` | -0.5 to 0.5, 0 to 1 | R | Colour panel (hardware strips) |
| `fx_x`, `fx_y` | -0.5 to 0.5, 0 to 1 | R | Modulation panel (hardware strips) |

#### Dynamics (hardware strips)

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Audibility` | 0–10 | R | Banana knob |
| `Comp` | 0–10 | R | The simple knob |
| `Comp.GainIn` | -24 to +24 dB | R | Potato |
| `Comp.Ratio` | 1–8 | R | Potato |
| `Comp.Threshold` | -40 to -3 dB | R | Potato |
| `Comp.Attack` | 0–200 ms | R | Potato |
| `Comp.Release` | 0–5000 ms | R | Potato |
| `Comp.Knee` | 0–1 | R | Potato |
| `Comp.GainOut` | -24 to +24 dB | R | Potato |
| `Comp.MakeUp` | 0/1 | R | Potato |
| `Gate` | 0–10 | R | The simple knob |
| `Gate.Threshold` | -60 to -10 dB | R | Potato |
| `Gate.Damping` | -60 to -10 dB | R | Potato |
| `Gate.BPSidechain` | 100–4000 Hz | R | Potato |
| `Gate.Attack` | 0–1000 ms | R | Potato |
| `Gate.Hold` | 0–5000 ms | R | Potato |
| `Gate.Release` | 0–5000 ms | R | Potato |
| `Denoiser` | 0–10 | R | Potato |
| `Denoiser.Threshold` | 0–10 | R | Same value as `Denoiser` |
| `Denoiser.Bypass` | 0/1 | R | Found in the binary templates |
| `Denoiser.Learn` | 0/1 | R | Found in the binary templates |

#### Pitch (Potato)

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Pitch.On` | 0/1 | R | |
| `Pitch.DryWet` | % | R | Read 100 by default |
| `Pitch.PitchValue` | -12 to +12 | R | |
| `Pitch.LoFormant`, `Pitch.MedFormant`, `Pitch.HiFormant` | -12 to +12 | R | `HighFormant` was also accepted, probably as a close match |
| `Pitch.RecallPreset` | preset index | R | Action. The value read back is meaningless. |

#### EQ

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `EQGain1`, `EQGain2`, `EQGain3` | -12 to +12 dB | R | Virtual strip bass / mid / treble |
| `EQ.on` | 0/1 | R | |
| `EQ.AB` | 0/1 | R | EQ memory A or B |
| `EQ.channel[j].cell[k].on` | 0/1 | R | `j` 0–7, `k` 0–5. On Potato, `channel[8]` returns -3. |
| `EQ.channel[j].cell[k].type` | 0–6 | R | Filter type |
| `EQ.channel[j].cell[k].f` | 20–20000 Hz | R | |
| `EQ.channel[j].cell[k].gain` | -36 to +18 dB | R | |
| `EQ.channel[j].cell[k].q` | 1–100 | R | |
| `Bass`, `Mid`, `Treble` | – | ✗ | Not on 3.1.2.2. Use `EQGain1`–`EQGain3`. |

#### FX sends (Potato)

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Reverb`, `Delay`, `Fx1`, `Fx2` | 0–10 | R | Send level |
| `PostReverb`, `PostDelay`, `PostFx1`, `PostFx2` | 0/1 | R | Post-fader send |

#### Devices and fades

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Device.name` | string | R | Current device (empty for virtual strips) |
| `Device.sr` | Hz | R | |
| `Device.mme`, `Device.wdm`, `Device.ks`, `Device.asio` | `"device name"` | W | Selects the input device |
| `FadeTo` | `(dB, ms)` | W | Fade gain to a target over a time |
| `FadeBy` | `(dB, ms)` | W | Fade gain by a relative amount |
| `AppGain` | `("app name", 0.0–1.0)` | W | Per-app gain on virtual strips |
| `AppMute` | `("app name", 0/1)` | W | Per-app mute on virtual strips |
| `App[j].Gain`, `App[j].Mute`, `App[j].Name` | – | ✗ | Not on 3.1.2.2 |

### Bus

`Bus[i].<parameter>`

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Mute` | 0/1 | R | |
| `Mono` | 0/1/2 | R | 0 off, 1 mono, 2 stereo reverse (Potato) |
| `Sel` | 0/1 | R | |
| `Monitor` | 0/1 | R | |
| `VAIO` | 0/1 | R | |
| `Gain` | -60 to +12 dB | R | |
| `Label` | string | R | String `Get` only |
| `EQ.on`, `EQ.AB` | 0/1 | R | |
| `EQ.channel[j].cell[k].on`, `.type`, `.f`, `.gain`, `.q` | as for strips | R | `j` 0–7, `k` 0–5 |
| `mode.normal` | 1 | R | Writing 1 selects this bus mode |
| `mode.Amix`, `mode.Bmix`, `mode.Repeat`, `mode.Composite` | 1 | R | |
| `mode.TVMix`, `mode.UpMix21`, `mode.UpMix41`, `mode.UpMix61` | 1 | R | |
| `mode.CenterOnly`, `mode.LFEOnly`, `mode.RearOnly` | 1 | R | |
| `ReturnReverb`, `ReturnDelay`, `ReturnFx1`, `ReturnFx2` | 0–10 | R | FX return level (Potato) |
| `Device.name`, `Device.sr` | string / Hz | R | |
| `Device.mme`, `Device.wdm`, `Device.ks`, `Device.asio` | `"device name"` | W | Selects the output device |
| `FadeTo`, `FadeBy` | `(dB, ms)` | W | |

### Command

`Command.<parameter>`. These are all actions, so they can't be read back. `Get` returns -1 or -3 for them.

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Shutdown` | 1 | – | Closes VoiceMeeter |
| `Show` | 1 | – | Shows the window |
| `Restart` | 1 | – | Restarts the audio engine |
| `Eject` | 1 | – | Ejects the cassette (recorder file) |
| `Reset` | 1 | – | Resets **all** settings |
| `Lock` | 0/1 | – | Locks the GUI |
| `Save` | `"path.xml"` | W | Saves settings |
| `Load` | `"path.xml"` | W | Loads settings |
| `SaveBUSEQ[i]`, `LoadBUSEQ[i]` | `"path"` | W | Bus EQ file |
| `SaveStripEQ[i]`, `LoadStripEQ[i]` | `"path"` | W | Strip EQ file |
| `RecallPreset` | preset index | W | |
| `Button[0-79].State` | 0/1 | – | MacroButtons push state |
| `Button[0-79].StateOnly` | 0/1 | – | Changes the state without running the button's script |
| `Button[0-79].Trigger` | 0/1 | – | Trigger state |
| `DialogShow.VBANCHAT` | 0/1 | – | Opens the VBAN chat dialog |

### Fx

These exist on Potato only.

| Parameter | Value | Probe |
|---|---|---|
| `Fx.Reverb.On` | 0/1 | R |
| `Fx.Reverb.AB` | 0/1 | R |
| `Fx.Delay.On` | 0/1 | R |
| `Fx.Delay.AB` | 0/1 | R |

### Patch

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Patch.asio[i]` | ASIO input channel | R | Patches ASIO inputs to strips |
| `Patch.OutA2[0-7]` … `Patch.OutA5[0-7]` | 0–64 | R | ASIO output patch for A2–A5. `[8]` returns -3. |
| `Patch.composite[0-7]` | 0 = default, otherwise a channel number | R | Composite bus mode routing |
| `Patch.insert[k]` | 0/1 | R | Insert point per input channel |
| `Patch.PostFaderComposite` | 0/1 | R | |
| `Patch.PostFxInsert` | 0/1 | R | |

### Option

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `Option.sr` | Hz | R | Preferred sample rate (48000 here) |
| `Option.ASIOsr` | Hz | R | |
| `Option.delay[0-4]` | 0–500 ms | R | Output delay for A1–A5 |
| `Option.buffer.mme`, `.wdm`, `.ks`, `.asio` | samples | R | Buffer size per driver type |
| `Option.mode.exclusif` | 0/1 | R | WDM exclusive mode |
| `Option.mode.swift` | 0/1 | R | WDM swift mode |
| `Option.MonitorOnSel` | 0/1 | R | |
| `Option.SliderMode` | 0/1 | R | Relative or absolute slider mode |

### Recorder

`Recorder.<parameter>` (Banana and Potato)

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `play`, `stop`, `record`, `pause` | 1 | R | Reads back the current transport state |
| `replay`, `ff`, `rew` | 1 | ✗ | Write-only actions. The binary has templates for them. |
| `goto` | `"hh:mm:ss"` | ✗ | Write-only |
| `load` | `"path"` | W | Loads an audio file |
| `A1`–`A5`, `B1`–`B3` | 0/1 | R | Playback output routing |
| `ArmStrip[0-7]`, `ArmBus[0-7]` | 0/1 | R | Recording sources |
| `mode.recbus` | 0/1 | R | |
| `mode.PlayOnLoad` | 0/1 | R | |
| `mode.Loop` | 0/1 | R | |
| `mode.MultiTrack` | 0/1 | R | |
| `samplerate` | 22050–96000 | R | |
| `bitResolution` | 8/16/24/32 | R | |
| `channel` | 1–8 | R | |
| `kbps` | 32–320 | R | MP3 bit rate |
| `FileType` | 1 wav, 2 aiff, 3 bwf, 100 mp3 | R | |
| `gain` | -60 to +12 dB | R | |
| `prerectime` | s | R | |

### VBAN

| Parameter | Value | Probe | Notes |
|---|---|---|---|
| `vban.Enable` | 0/1 | R | Float `Get` only. String `Get` returns -10. |
| `vban.instream[i].on` | 0/1 | R | |
| `vban.instream[i].name` | string (16 chars max) | R | |
| `vban.instream[i].ip` | string | R | |
| `vban.instream[i].port` | 1024–65535 | R | |
| `vban.instream[i].sr`, `.channel`, `.bit` | – | R | Read-only for incoming streams |
| `vban.instream[i].quality` | 0–4 | R | Network quality |
| `vban.instream[i].route` | strip index | R | |
| `vban.outstream[i].on`, `.name`, `.ip`, `.port` | as for instream | R | |
| `vban.outstream[i].sr` | 11025–96000 | R | |
| `vban.outstream[i].channel` | 1–8 | R | |
| `vban.outstream[i].bit` | 1 = 16-bit, 2 = 24-bit | R | |
| `vban.outstream[i].quality` | 0–4 | R | |
| `vban.outstream[i].route` | bus index | R | |

On Potato, stream indices 0–7 are audio and index 8 is `MIDI1`. `vban.midistream[...]` and `vban.textstream[...]` return -3.

## Gotchas

- **The parser accepts close matches**, so `Get` returning 0 doesn't prove a name is correct. The probe found these examples:

  | Name sent | What it actually read |
  |---|---|
  | `Bus[0].Limit` | The bus label |
  | `Strip[0].Monitor` | The `Mono` value |
  | `Strip[0].Sel` | Not a strip parameter; probably `Solo` |
  | `Strip[0].Comp.On` | `Comp` |
  | `Strip[0].Gate.On` | `Gate` |
  | `Strip[i].GainLayer[8]` | Accepted, although layers are 0–7 |
  | `vban.instream[9]` | Accepted, although Potato has 0–8 |
  | `Recorder.state` | Probably `stop` |

  Truly unknown names (`Foo.Bar`, `Strip[0].Foo`) do return -3, so typos usually but not always fail. Check names against this document rather than relying on the return code.

- **Strings and floats are separate calls.** `Label` and `Device.name` return -1 from `GetParameterFloat` but 0 from `GetParameterStringW`.

- **Write-only parameters return -1 on `Get`**, the same code as a general error. `Command.*` actions return -3 on `Get`, but they are valid to `Set`.

- **Call `VBVMR_IsParametersDirty` after login** before trusting `Get` results; the first reads can be stale. The probe polled it for about half a second first.

- **Raw Command in the plugin** treats a parameter it can't read back as write-only and sets it to 1 on each press (see [README](README.md#52-raw-command-scripts)).

## What the plugin wraps

`Library/Voicemeeter/RemoteWrapper.cs` imports 11 of the 30 functions:

| Wrapped | Not wrapped |
|---|---|
| `Login`, `Logout`, `RunVoicemeeter`, `GetVoicemeeterType` | `GetVoicemeeterVersion` |
| `GetParameterFloat`, `SetParameterFloat` | `GetParameterStringA`, `SetParameterStringA`, `SetParameters` (ANSI) |
| `GetParameterStringW`, `SetParameterStringW`, `SetParametersW` | `Input_*` / `Output_*` device enumeration |
| `IsParametersDirty`, `GetLevel` | `GetMidiMessage`, `SendMidiMessage` |
| | `MacroButton_IsDirty`, `MacroButton_GetStatus`, `MacroButton_SetStatus` |
| | `AudioCallbackRegister`, `AudioCallbackStart`, `AudioCallbackStop`, `AudioCallbackUnregister` |

Of these, the version query (for diagnostics) and device enumeration (for a device picker) would be the easiest to add. The MacroButton functions would let a button read MacroButtons state directly.

## Re-running the probe

To check another edition or version, save this as `probe.ps1`, write candidate names to a text file (one per line), and run `pwsh -NoProfile -File probe.ps1 names.txt results.tsv` while VoiceMeeter is running. The script only calls `Get` functions.

```powershell
param([string]$NamesFile, [string]$OutFile)
Add-Type -TypeDefinition @"
using System; using System.Text; using System.Runtime.InteropServices;
public static class VM {
  const string D = @"C:\Program Files (x86)\VB\Voicemeeter\VoicemeeterRemote64.dll";
  [DllImport(D)] public static extern int VBVMR_Login();
  [DllImport(D)] public static extern int VBVMR_Logout();
  [DllImport(D)] public static extern int VBVMR_GetVoicemeeterType(ref int t);
  [DllImport(D)] public static extern int VBVMR_GetVoicemeeterVersion(ref int v);
  [DllImport(D)] public static extern int VBVMR_IsParametersDirty();
  [DllImport(D, CharSet=CharSet.Ansi)] public static extern int VBVMR_GetParameterFloat(string n, ref float v);
  [DllImport(D)] public static extern int VBVMR_GetParameterStringW([MarshalAs(UnmanagedType.LPStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder s);
}
"@
"login=$([VM]::VBVMR_Login())"
$t = 0; [void][VM]::VBVMR_GetVoicemeeterType([ref]$t)
$v = 0; [void][VM]::VBVMR_GetVoicemeeterVersion([ref]$v)
"type=$t version=$(($v -shr 24) -band 255).$(($v -shr 16) -band 255).$(($v -shr 8) -band 255).$($v -band 255)"
for ($i = 0; $i -lt 50; $i++) { [void][VM]::VBVMR_IsParametersDirty(); Start-Sleep -Milliseconds 10 }
$out = foreach ($n in Get-Content $NamesFile) {
  if (-not $n.Trim()) { continue }
  $f = 0.0; $rf = [VM]::VBVMR_GetParameterFloat($n, [ref]$f)
  $sb = New-Object System.Text.StringBuilder 1024; $rs = [VM]::VBVMR_GetParameterStringW($n, $sb)
  "{0}`t{1}`t{2}`t{3}`t{4}" -f $n, $rf, $f, $rs, $sb.ToString()
}
$out | Set-Content $OutFile
[void][VM]::VBVMR_Logout()
```

Output columns: name, float return code, float value, string return code, string value.

To list the script templates in the engine binary, extract the ASCII strings from `voicemeeter8x64.exe` (or `voicemeeterpro_x64.exe` for Banana, `voicemeeter_x64.exe` for Basic) and keep the lines that match `^[A-Za-z]+(\[%i\])?(\.[A-Za-z0-9_]+(\[%i\])?)+ ?= `.
