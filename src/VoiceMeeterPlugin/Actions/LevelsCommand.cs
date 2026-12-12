// This file is part of the VoiceMeeterPlugin project.
//
// Copyright (c) 2024 Dominic Ris
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NON-INFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

namespace Loupedeck.VoiceMeeterPlugin.Actions;

using System.Diagnostics;
using System.Globalization;

using Extensions;

using Helpers;

using Library.Voicemeeter;

using Services;

using SkiaSharp;

/// <summary>
/// One command instance serves every Level Display button, and <see cref="PluginCommand.ActionImageChanged()"/> redraws
/// all of them. So every button's binding keeps its own subscription, and a level change only marks the meters dirty;
/// a timer redraws them at most <see cref="RedrawInterval"/> apart, however often the levels change.
/// </summary>
public class LevelsCommand : ActionEditorCommand
{
    private static readonly TimeSpan RedrawInterval = TimeSpan.FromMilliseconds(66);
    private static readonly TimeSpan SlowRedrawThreshold = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromMinutes(5);

    // A redraw only counts as slow if a meter was drawn this recently before it was requested. Otherwise no meter is
    // probably on screen, and the host has no reason to ask for images.
    private static readonly TimeSpan VisibleWindow = TimeSpan.FromSeconds(5);

    private VoiceMeeterService VmService { get; }

    // Subscriptions by binding StateKey. A binding whose button was edited or removed keeps its subscription until
    // unload; it only costs an occasional extra redraw.
    private readonly Dictionary<String, IDisposable> _subscriptions = new(StringComparer.Ordinal);
    private readonly Object _subscriptionLock = new();
    private readonly RateLimitedLog _slowRedrawLog = new(TimeSpan.FromSeconds(30));
    private Timer _redrawTimer;
    private Int32 _dirty;

    // Redraw statistics, as Stopwatch timestamps; 0 means no redraw is waiting for the host to ask for images.
    private Int64 _redrawRequestedAt;
    private Int64 _lastImageServedAt;
    private Int64 _lastHeartbeatAt = Stopwatch.GetTimestamp();
    private Int32 _redrawsRequested;
    private Int32 _imagesServed;
    private Int32 _slowRedraws;
    private Int64 _maxRedrawLatencyTicks;

    public LevelsCommand()
    {
        base.IsWidget = true;
        this.DisplayName = "Level Display";
        this.Description = "Displays a stereo level meter for a VoiceMeeter strip or bus";

        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("name", "Display Name", "Label shown on device (e.g., 'Mic', 'Desktop Audio')")
                .SetRequired()
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorListbox("channel_preset", "Channel Preset", "A strip or bus (left and right together), or Custom for a single channel number")
                .SetRequired()
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorSlider("channel_number", "Custom Channel Number", "Manual channel number (0-99, only if 'Custom' preset selected)")
                .SetValues(0, 99, 0, 1)
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorListbox("channel_type", "Level Type", "Which stage of audio processing to monitor")
                .SetRequired()
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("bgcolor", "Background Color (Optional)", "Hex color for the background (e.g., #202020); black if empty")
                .SetRegex("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$")
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("fgcolor", "Bar Color (Optional)", "Hex color for the level bars (e.g., #00FF00); if empty, bars are green, yellow above -20 dB and red above -10 dB")
                .SetRegex("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$")
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("textcolor", "Name Color (Optional)", "Hex color for the name text (e.g., #FFFF00); white if empty")
                .SetRegex("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$")
        );

        this.ActionEditor.ListboxItemsRequested += (_, e) =>
        {
            if (e.ControlName == "channel_preset")
            {
                e.Items.Add(new ActionEditorListboxItem(LevelChannels.CustomPreset, "Custom (use slider below)", "Manually specify channel number"));

                // Presets are only offered for the strips and buses of the detected edition.
                var config = TryGetConfig();
                if (config != null)
                {
                    foreach (var preset in LevelChannels.GetPresets(config))
                    {
                        e.Items.Add(new ActionEditorListboxItem(preset.Id, preset.DisplayName, preset.Description));
                    }
                }
            }
            else if (e.ControlName == "channel_type")
            {
                e.Items.Add(new ActionEditorListboxItem("type_PreFaderInput", "Pre-Fader Input", "Input level before the volume fader"));
                e.Items.Add(new ActionEditorListboxItem("type_PostFaderInput", "Post-Fader Input", "Input level after the volume fader"));
                e.Items.Add(new ActionEditorListboxItem("type_PostMuteInput", "Post-Mute Input", "Input level after the mute button"));
                e.Items.Add(new ActionEditorListboxItem("type_Output", "Output", "Bus output level. Output presets always use this; input presets use Post-Fader Input instead"));
            }
        };

        this.VmService = VoiceMeeterService.Instance;
    }

    protected override Boolean OnLoad()
    {
        this._redrawTimer = new Timer(_ => this.OnRedrawTimer(), null, RedrawInterval, RedrawInterval);
        return base.OnLoad();
    }

    protected override Boolean OnUnload()
    {
        this._redrawTimer?.Dispose();
        this._redrawTimer = null;

        lock (this._subscriptionLock)
        {
            foreach (var subscription in this._subscriptions.Values)
            {
                subscription?.Dispose();
            }

            this._subscriptions.Clear();
        }

        return base.OnUnload();
    }

    protected override String GetCommandDisplayName(ActionEditorActionParameters actionParameters)
    {
        var parameters = GetParameters(actionParameters);
        if (parameters == null)
        {
            return null;
        }

        var binding = this.CreateBinding(parameters);
        this.EnsureRegistered(binding);
        return this.VmService.StateManager.GetLevelDisplayName(binding);
    }

    protected override BitmapImage GetCommandImage(ActionEditorActionParameters actionParameters, Int32 imageWidth, Int32 imageHeight)
    {
        var parameters = GetParameters(actionParameters);
        if (parameters == null)
        {
            return null;
        }

        var binding = this.CreateBinding(parameters);
        this.EnsureRegistered(binding);
        this.RecordImageServed();
        return this.VmService.StateManager.GetLevelImage(binding, imageWidth, imageHeight);
    }

    private VoiceMeeterStateManager.LevelBinding CreateBinding(LevelParameters parameters) =>
        this.VmService.StateManager.CreateLevelBinding(parameters.Name, parameters.LevelType, parameters.ChannelNumbers, parameters.BackgroundColor, parameters.BarColor, parameters.NameColor);

    private void EnsureRegistered(VoiceMeeterStateManager.LevelBinding binding)
    {
        lock (this._subscriptionLock)
        {
            if (this._subscriptions.ContainsKey(binding.StateKey))
            {
                return;
            }

            // Reserve the key first: Subscribe() can call back straight away, and the callback only marks the meters dirty.
            this._subscriptions[binding.StateKey] = null;
        }

        this.VmService.StateManager.RegisterLevelTarget(binding);
        var subscription = this.VmService.StateManager.Subscribe(binding, this.MarkDirty);

        lock (this._subscriptionLock)
        {
            this._subscriptions[binding.StateKey] = subscription;
        }
    }

    private void MarkDirty() => Interlocked.Exchange(ref this._dirty, 1);

    private void OnRedrawTimer()
    {
        try
        {
            if (Interlocked.Exchange(ref this._dirty, 0) == 1)
            {
                this.RequestRedraw();
            }

            this.LogHeartbeatIfDue();
        }
        catch (Exception ex)
        {
            // Never let a timer callback take down the plugin; the next tick tries again.
            PluginLog.Warning(ex, "VM level display: redraw failed");
        }
    }

    private void RequestRedraw()
    {
        var now = Stopwatch.GetTimestamp();
        var pendingSince = Interlocked.CompareExchange(ref this._redrawRequestedAt, now, 0);
        if (pendingSince != 0)
        {
            // The host hasn't asked for images since the last request; say so if it's been ignoring us for a while.
            var waiting = Stopwatch.GetElapsedTime(pendingSince, now);
            if (waiting >= SlowRedrawThreshold && WasVisibleAt(pendingSince, Interlocked.Read(ref this._lastImageServedAt)))
            {
                this._slowRedrawLog.Warning($"VM level display: host has not redrawn for {waiting.TotalMilliseconds:0} ms after a redraw request");
            }
        }

        Interlocked.Increment(ref this._redrawsRequested);
        this.ActionImageChanged();
    }

    private static Boolean WasVisibleAt(Int64 requestedAt, Int64 lastServedAt) =>
        lastServedAt != 0 && Stopwatch.GetElapsedTime(lastServedAt, requestedAt) < VisibleWindow;

    private void RecordImageServed()
    {
        Interlocked.Increment(ref this._imagesServed);
        var previousServedAt = Interlocked.Exchange(ref this._lastImageServedAt, Stopwatch.GetTimestamp());

        var requestedAt = Interlocked.Exchange(ref this._redrawRequestedAt, 0);
        if (requestedAt == 0 || !WasVisibleAt(requestedAt, previousServedAt))
        {
            return;
        }

        var latency = Stopwatch.GetElapsedTime(requestedAt);
        if (latency >= SlowRedrawThreshold)
        {
            Interlocked.Increment(ref this._slowRedraws);
        }

        var latencyTicks = latency.Ticks;
        var max = Interlocked.Read(ref this._maxRedrawLatencyTicks);
        while (latencyTicks > max)
        {
            var seen = Interlocked.CompareExchange(ref this._maxRedrawLatencyTicks, latencyTicks, max);
            if (seen == max)
            {
                break;
            }

            max = seen;
        }
    }

    private void LogHeartbeatIfDue()
    {
        var now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(this._lastHeartbeatAt, now) < HeartbeatInterval)
        {
            return;
        }

        this._lastHeartbeatAt = now;

        Int32 bindings;
        lock (this._subscriptionLock)
        {
            bindings = this._subscriptions.Count;
        }

        var requested = Interlocked.Exchange(ref this._redrawsRequested, 0);
        var served = Interlocked.Exchange(ref this._imagesServed, 0);
        var slow = Interlocked.Exchange(ref this._slowRedraws, 0);
        var maxLatency = TimeSpan.FromTicks(Interlocked.Exchange(ref this._maxRedrawLatencyTicks, 0));
        PluginLog.Info($"VM level display: heartbeat bindings={bindings} redrawsRequested={requested} imagesServed={served} slowRedraws={slow} maxRedrawLatency={maxLatency.TotalMilliseconds:0}ms");
    }

    private static VoiceMeeterConfiguration TryGetConfig() =>
        Remote.Version == RunVoicemeeterParam.None ? null : VoiceMeeterHelper.Config;

    private sealed record LevelParameters(String Name, LevelType LevelType, Int32[] ChannelNumbers, SKColor BackgroundColor, SKColor? BarColor, SKColor NameColor);

    private static LevelParameters GetParameters(ActionEditorActionParameters actionParameters)
    {
        actionParameters.TryGetString("name", out var name);
        actionParameters.TryGetString("channel_preset", out var preset);
        actionParameters.TryGetInt32("channel_number", out var customChannelNumber);
        actionParameters.TryGetString("channel_type", out var channelType);
        actionParameters.TryGetString("bgcolor", out var bgColor);
        actionParameters.TryGetString("fgcolor", out var fgColor);
        actionParameters.TryGetString("textcolor", out var textColor);

        if (!Enum.TryParse<LevelType>(channelType?.Replace("type_", ""), out var levelType))
        {
            return null;
        }

        // A custom channel is metered on its own; presets meter left and right together.
        Int32[] channelNumbers = [customChannelNumber];
        if (!String.IsNullOrEmpty(preset) && preset != LevelChannels.CustomPreset)
        {
            var config = TryGetConfig();
            var target = config == null ? null : LevelChannels.Resolve(config, preset);
            if (target == null)
            {
                // Unknown preset, or a strip/bus the detected edition doesn't have.
                return null;
            }

            channelNumbers = target.ChannelNumbers;

            // Input and output levels are numbered separately, so the level type has to match the preset.
            if (target.IsOutput)
            {
                levelType = LevelType.Output;
            }
            else if (levelType == LevelType.Output)
            {
                levelType = LevelType.PostFaderInput;
            }
        }

        return new LevelParameters(
            String.IsNullOrEmpty(name) ? "Unknown" : name,
            levelType,
            channelNumbers,
            SKColor.TryParse(bgColor, out var bg) ? bg : SKColors.Black,
            SKColor.TryParse(fgColor, out var fg) ? fg : null,
            SKColor.TryParse(textColor, out var text) ? text : SKColors.White);
    }
}
