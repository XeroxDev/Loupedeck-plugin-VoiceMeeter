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

using System.Reactive.Linq;
using System.Reactive.Subjects;

using Extensions;

using Helpers;

using Library.Voicemeeter;

using Services;

using SkiaSharp;

public class LevelsCommand : ActionEditorCommand
{
    private VoiceMeeterService VmService { get; }
    private Subject<Boolean> OnDestroy { get; } = new();

    public LevelsCommand()
    {
        this.DisplayName = "Level Display";
        this.Description = "Displays audio level meters for VoiceMeeter channels";

        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("name", "Display Name", "Label shown on device (e.g., 'Mic', 'Desktop Audio')")
                .SetRequired()
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorListbox("channel_preset", "Channel Preset", "Select a predefined channel or use custom")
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
            new ActionEditorTextbox("bgcolor", "Background Color (Optional)", "Hex color for background (e.g., #FF0000 for red)")
                .SetRegex("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$")
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("fgcolor", "Foreground Color (Optional)", "Hex color for level bar (e.g., #00FF00 for green)")
                .SetRegex("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$")
        );

        this.ActionEditor.ListboxItemsRequested += (_, e) =>
        {
            if (e.ControlName == "channel_preset")
            {
                e.Items.Add(new ActionEditorListboxItem("preset_custom", "Custom (use slider below)", "Manually specify channel number"));
                e.Items.Add(new ActionEditorListboxItem("preset_strip1_left", "Strip 1 - Left", "Hardware Input 1 Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_strip1_right", "Strip 1 - Right", "Hardware Input 1 Right"));
                e.Items.Add(new ActionEditorListboxItem("preset_strip2_left", "Strip 2 - Left", "Hardware Input 2 Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_strip2_right", "Strip 2 - Right", "Hardware Input 2 Right"));
                e.Items.Add(new ActionEditorListboxItem("preset_strip3_left", "Strip 3 - Left", "Hardware Input 3 Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_strip3_right", "Strip 3 - Right", "Hardware Input 3 Right"));
                e.Items.Add(new ActionEditorListboxItem("preset_vaio_left", "VAIO - Left", "Virtual Input Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_vaio_right", "VAIO - Right", "Virtual Input Right"));
                e.Items.Add(new ActionEditorListboxItem("preset_aux_left", "AUX - Left", "Virtual Input AUX Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_aux_right", "AUX - Right", "Virtual Input AUX Right"));
                e.Items.Add(new ActionEditorListboxItem("preset_a1_left", "Bus A1 - Left", "Output A1 Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_a1_right", "Bus A1 - Right", "Output A1 Right"));
                e.Items.Add(new ActionEditorListboxItem("preset_a2_left", "Bus A2 - Left", "Output A2 Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_a2_right", "Bus A2 - Right", "Output A2 Right"));
                e.Items.Add(new ActionEditorListboxItem("preset_a3_left", "Bus A3 - Left", "Output A3 Left"));
                e.Items.Add(new ActionEditorListboxItem("preset_a3_right", "Bus A3 - Right", "Output A3 Right"));
            }
            else if (e.ControlName == "channel_type")
            {
                e.Items.Add(new ActionEditorListboxItem("type_PreFaderInput", "Pre-Fader Input", "Level before volume fader"));
                e.Items.Add(new ActionEditorListboxItem("type_PostFaderInput", "Post-Fader Input", "Level after volume fader"));
                e.Items.Add(new ActionEditorListboxItem("type_PostMuteInput", "Post-Mute Input", "Level after mute button"));
                e.Items.Add(new ActionEditorListboxItem("type_Output", "Output", "Final output level"));
            }
        };

        this.VmService = VoiceMeeterService.Instance;
    }

    protected override Boolean OnLoad()
    {
        this.VmService.Levels
            .TakeUntil(this.OnDestroy)
            .Subscribe(_ => this.ActionImageChanged());

        return base.OnLoad();
    }

    protected override Boolean OnUnload()
    {
        this.OnDestroy.OnNext(true);
        return base.OnUnload();
    }

    protected override String GetCommandDisplayName(ActionEditorActionParameters actionParameters)
    {
        Tuple<String, Levels.Channel, SKColor, SKColor> parameters;
        try
        {
            parameters = GetParameters(actionParameters);
        }
        catch (Exception)
        {
            return null;
        }

        if (parameters == null)
        {
            return null;
        }

        var (name, channel, _, _) = parameters;

        this.VmService.Levels.AddChannel(channel);

        var currentValue = 0f;

        try
        {
            currentValue = Remote.GetLevel(channel.LevelType, channel.ChannelNumber);
        }
        catch (Exception)
        {
            // ignore
        }
        
        currentValue = (Single)Math.Round(currentValue, 10);
        
        return $"{name} - {currentValue:P0}";
    }

    protected override BitmapImage GetCommandImage(ActionEditorActionParameters actionParameters, Int32 imageWidth, Int32 imageHeight)
    {
        Tuple<String, Levels.Channel, SKColor, SKColor> parameters;
        try
        {
            parameters = GetParameters(actionParameters);
        }
        catch (Exception)
        {
            return null;
        }

        if (parameters == null)
        {
            return null;
        }

        var (name, channel, bgColor, fgColor) = parameters;

        this.VmService.Levels.AddChannel(channel);

        var currentValue = 0f;

        try
        {
            currentValue = Remote.GetLevel(channel.LevelType, channel.ChannelNumber);
        }
        catch (Exception)
        {
            // ignore
        }

        currentValue = (Single)Math.Round(currentValue, 10);
        
        if (currentValue < 0)
        {
            currentValue = 0;
        }
        
        if (currentValue > 1)
        {
            currentValue = 1;
        }

        return DrawingHelper.DrawVolumeBar(PluginImageSize.Width60, bgColor.ToBitmapColor(), fgColor.ToBitmapColor(), currentValue, 0, 1, 1, "", name, false);
    }

    private static Tuple<String, Levels.Channel, SKColor, SKColor> GetParameters(ActionEditorActionParameters actionParameters)
    {
        actionParameters.TryGetString("name", out var name);
        actionParameters.TryGetString("channel_preset", out var preset);
        actionParameters.TryGetInt32("channel_number", out var customChannelNumber);
        actionParameters.TryGetString("channel_type", out var channelType);
        actionParameters.TryGetString("bgcolor", out var bgColor);
        actionParameters.TryGetString("fgcolor", out var fgColor);

        var channelNumber = preset switch
        {
            "preset_strip1_left" => InputChannel.Strip1Left,
            "preset_strip1_right" => InputChannel.Strip1Right,
            "preset_strip2_left" => InputChannel.Strip2Left,
            "preset_strip2_right" => InputChannel.Strip2Right,
            "preset_strip3_left" => InputChannel.Strip3Left,
            "preset_strip3_right" => InputChannel.Strip3Right,
            "preset_vaio_left" => InputChannel.VaioLeft,
            "preset_vaio_right" => InputChannel.VaioRight,
            "preset_aux_left" => InputChannel.AuxLeft,
            "preset_aux_right" => InputChannel.AuxRight,
            "preset_a1_left" => OutputChannel.A1Left,
            "preset_a1_right" => OutputChannel.A1Right,
            "preset_a2_left" => OutputChannel.A2Left,
            "preset_a2_right" => OutputChannel.A2Right,
            "preset_a3_left" => OutputChannel.A3Left,
            "preset_a3_right" => OutputChannel.A3Right,
            _ => customChannelNumber
        };

        var type = channelType.Replace("type_", "");
        if (!Enum.TryParse<LevelType>(type, out var levelType))
        {
            return null;
        }

        var channel = new Levels.Channel { LevelType = levelType, ChannelNumber = channelNumber };

        return new Tuple<String, Levels.Channel, SKColor, SKColor>(
            String.IsNullOrEmpty(name) ? "Unknown" : name,
            channel,
            SKColor.TryParse(bgColor, out var bg) ? bg : ColorHelper.Inactive,
            SKColor.TryParse(fgColor, out var fg) ? fg : SKColors.White);
    }
}