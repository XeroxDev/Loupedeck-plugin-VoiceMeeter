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

using System.Globalization;

using Extensions;

using Helpers;

using Library.Voicemeeter;

using Services;

using SkiaSharp;

public class LevelsCommand : ActionEditorCommand
{
    private VoiceMeeterService VmService { get; }
    private IDisposable _subscription;
    private VoiceMeeterStateManager.LevelBinding _binding;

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

    protected override Boolean OnUnload()
    {
        if (this._subscription != null)
        {
            this._subscription.Dispose();
            this._subscription = null;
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
        return this.VmService.StateManager.GetLevelImage(binding, imageWidth, imageHeight);
    }

    private VoiceMeeterStateManager.LevelBinding CreateBinding(LevelParameters parameters) =>
        this.VmService.StateManager.CreateLevelBinding(parameters.Name, parameters.LevelType, parameters.ChannelNumbers, parameters.BackgroundColor, parameters.BarColor);

    private void EnsureRegistered(VoiceMeeterStateManager.LevelBinding binding)
    {
        if (this._binding?.StateKey == binding.StateKey)
        {
            return;
        }

        this._binding = binding;
        this.VmService.StateManager.RegisterLevelTarget(binding);

        this._subscription?.Dispose();
        this._subscription = this.VmService.StateManager.Subscribe(binding, () => this.ActionImageChanged());
    }

    private static VoiceMeeterConfiguration TryGetConfig() =>
        Remote.Version == RunVoicemeeterParam.None ? null : VoiceMeeterHelper.Config;

    private sealed record LevelParameters(String Name, LevelType LevelType, Int32[] ChannelNumbers, SKColor BackgroundColor, SKColor? BarColor);

    private static LevelParameters GetParameters(ActionEditorActionParameters actionParameters)
    {
        actionParameters.TryGetString("name", out var name);
        actionParameters.TryGetString("channel_preset", out var preset);
        actionParameters.TryGetInt32("channel_number", out var customChannelNumber);
        actionParameters.TryGetString("channel_type", out var channelType);
        actionParameters.TryGetString("bgcolor", out var bgColor);
        actionParameters.TryGetString("fgcolor", out var fgColor);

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
            SKColor.TryParse(fgColor, out var fg) ? fg : null);
    }
}
