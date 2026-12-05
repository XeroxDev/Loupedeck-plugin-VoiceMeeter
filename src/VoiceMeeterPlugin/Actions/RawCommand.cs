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
using System.Text.RegularExpressions;

using Helpers;

using Library.Voicemeeter;

using Services;

using SkiaSharp;

public class RawCommand : MultistateActionEditorCommand
{
    private VoiceMeeterService VmService { get; }

    // One action instance serves every Raw Command on the device: track each target it registered,
    // tagged with the parameters of the button it belongs to (needed for SetCurrentState).
    private TargetRegistry<ActionEditorActionParameters> _targets;
    private RedrawCoalescer _redraw;

    public RawCommand()
    {
        base.IsWidget = true;
        this.DisplayName = "Raw Command";
        this.Description = "Toggle a Voicemeeter parameter or execute a raw Voicemeeter script";

        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("name", "Display Name", "Name displayed on the device itself").SetRequired()
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("api", "API", "Enter a parameter name to toggle, or a script such as Strip[0].Mute = %toggle%; Bus[0].Mono = 1. Use %toggle% to invert the current value of a readable parameter.").SetRequired()
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("oncolor", "On Color", "The color it should use in hex (#rrggbb example: #FF0000 = red)").SetRegex("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$")
        );
        this.ActionEditor.AddControlEx(
            new ActionEditorTextbox("offcolor", "Off Color", "The color it should use in hex (#rrggbb example: #FF0000 = red)").SetRegex("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$")
        );

        this.VmService = VoiceMeeterService.Instance;
        this.AddState("Off", "If the action is off");
        this.AddState("On", "If the action is on");
    }

    protected override Boolean OnLoad()
    {
        this._redraw = new RedrawCoalescer(() => this.ActionImageChanged());
        this._targets = new TargetRegistry<ActionEditorActionParameters>(
            key => this.VmService.StateManager.UnregisterRawCommandTarget(key),
            () => this._redraw?.Request());
        return base.OnLoad();
    }

    protected override Boolean OnUnload()
    {
        this._targets?.Dispose();
        this._targets = null;

        this._redraw?.Dispose();
        this._redraw = null;

        return base.OnUnload();
    }

    protected override String GetCommandDisplayName(ActionEditorActionParameters actionParameters, Int32 stateIndex)
    {
        (String Name, String Api, SKColor OnColor, SKColor OffColor) parameters;
        try
        {
            parameters = GetParameters(actionParameters);
        }
        catch (Exception)
        {
            return "Unknown";
        }

        var (name, _, _, _) = parameters;
        return $"{name} - {(stateIndex == 0 ? "Off" : "On")}";
    }

    protected override BitmapImage GetCommandImage(ActionEditorActionParameters actionParameters, Int32 stateIndex, Int32 imageWidth, Int32 imageHeight)
    {
        (String Name, String Api, SKColor OnColor, SKColor OffColor) parameters;
        try
        {
            parameters = GetParameters(actionParameters);
        }
        catch (Exception)
        {
            return null;
        }

        var binding = this.VmService.StateManager.CreateRawCommandBinding(parameters.Name, parameters.Api, parameters.OnColor, parameters.OffColor);
        this.EnsureRegistered(binding, actionParameters);
        return this.VmService.StateManager.GetRawCommandImage(binding);
    }

    protected override Boolean RunCommand(ActionEditorActionParameters actionParameters)
    {
        (String Name, String Api, SKColor OnColor, SKColor OffColor) parameters;
        try
        {
            parameters = GetParameters(actionParameters);
        }
        catch (Exception)
        {
            return false;
        }

        var binding = this.VmService.StateManager.CreateRawCommandBinding(parameters.Name, parameters.Api, parameters.OnColor, parameters.OffColor);
        this.EnsureRegistered(binding, actionParameters);

        try
        {
            if (IsScript(binding.Api))
            {
                var script = BuildScript(binding.Api);
                Remote.SetParameters(script);

                // Voicemeeter applies scripts asynchronously: reading the state target back right away often
                // still returns the old value, and the button flashed back until the next refresh. Take the
                // value the script assigns to it instead; if it doesn't assign one, the next refresh decides.
                if (TryGetAssignedState(script, binding.Target, out var stateTarget))
                {
                    this.VmService.StateManager.UpdateRawCommandState(binding, stateTarget);
                    this.SetCurrentState(actionParameters, stateTarget ? 1 : 0);
                }
            }
            else
            {
                if (TryReadBooleanState(binding.Api, out var currentValue))
                {
                    var newState = !currentValue;
                    Remote.SetParameter(binding.Api, newState ? 1 : 0);
                    this.VmService.StateManager.UpdateRawCommandState(binding, newState);
                    this.SetCurrentState(actionParameters, newState ? 1 : 0);
                }
                else
                {
                    Remote.SetParameter(binding.Api, 1);
                    this.VmService.StateManager.UpdateRawCommandState(binding, true);
                    this.SetCurrentState(actionParameters, 1);
                }
            }
        }
        catch (Exception)
        {
            return false;
        }

        return true;
    }

    private void EnsureRegistered(VoiceMeeterStateManager.RawCommandBinding binding, ActionEditorActionParameters actionParameters)
    {
        var targets = this._targets;
        if (targets == null)
        {
            // Not loaded yet: register so the image can be drawn, without tracking.
            this.VmService.StateManager.RegisterRawCommandTarget(binding);
            return;
        }

        if (!targets.Touch(binding.StateKey, actionParameters))
        {
            return;
        }

        // Subscribe invokes the callback immediately, and SetCurrentState calls back into the SDK,
        // so this runs outside any lock.
        this.VmService.StateManager.RegisterRawCommandTarget(binding);
        targets.SetSubscription(binding.StateKey, this.VmService.StateManager.Subscribe(binding, () => this.OnStateChanged(binding)));
    }

    private void OnStateChanged(VoiceMeeterStateManager.RawCommandBinding binding)
    {
        var state = this.VmService.StateManager.GetRawCommandState(binding);
        var parameters = this._targets?.GetTag(binding.StateKey);
        if (parameters != null)
        {
            this.SetCurrentState(parameters, state ? 1 : 0);
        }

        this._redraw?.Request();
    }

    private static (String Name, String Api, SKColor OnColor, SKColor OffColor) GetParameters(ActionEditorActionParameters actionParameters)
    {
        actionParameters.TryGetString("name", out var name);
        actionParameters.TryGetString("api", out var api);
        actionParameters.TryGetString("oncolor", out var onColor);
        actionParameters.TryGetString("offcolor", out var offColor);

        return (
            String.IsNullOrEmpty(name) ? "Unknown" : name,
            String.IsNullOrEmpty(api) ? "Strip[1].Gain" : api,
            SKColor.TryParse(onColor, out var on) ? on : ColorHelper.Active,
            SKColor.TryParse(offColor, out var off) ? off : ColorHelper.Inactive);
    }

    private static Boolean IsScript(String api) =>
        api?.Contains("=") == true || api?.Contains(";") == true;

    private static String BuildScript(String api)
    {
        var commands = Regex.Split(api, @"[;\r\n,]");
        for (var i = 0; i < commands.Length; i++)
        {
            commands[i] = BuildCommand(commands[i]);
        }

        return String.Join(";", commands);
    }

    private static String BuildCommand(String command)
    {
        var trimmedCommand = command.Trim();
        if (String.IsNullOrWhiteSpace(trimmedCommand))
        {
            return trimmedCommand;
        }

        if (!trimmedCommand.Contains("%toggle%"))
        {
            return trimmedCommand;
        }

        if (!TryReadBooleanState(GetCommandTarget(trimmedCommand), out var currentValue))
        {
            throw new InvalidOperationException($"The command '{trimmedCommand}' cannot be toggled.");
        }

        return trimmedCommand.Replace("%toggle%", currentValue ? "0" : "1");
    }

    // The last assignment to target in a built script (toggles already expanded), read the same way as
    // TryReadBooleanState reads Voicemeeter: exactly 1 is on.
    private static Boolean TryGetAssignedState(String script, String target, out Boolean value)
    {
        value = false;
        if (String.IsNullOrWhiteSpace(script) || String.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        var found = false;
        foreach (var command in script.Split(';'))
        {
            var assignmentIndex = command.IndexOf('=');
            if (assignmentIndex < 0 || !String.Equals(GetCommandTarget(command), target.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (Single.TryParse(command[(assignmentIndex + 1)..].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var assigned))
            {
                value = (Int32)assigned == 1;
                found = true;
            }
        }

        return found;
    }

    private static Boolean TryReadBooleanState(String api, out Boolean value)
    {
        value = false;

        if (String.IsNullOrWhiteSpace(api))
        {
            return false;
        }

        var probe = 0f;
        var result = RemoteWrapper.GetParameter(api, ref probe);
        if (result != 0)
        {
            return false;
        }

        value = (Int32)probe == 1;
        return true;
    }

    private static String GetPrimaryTarget(String api) =>
        GetCommandTarget(Regex.Split(api ?? String.Empty, @"[;\r\n,]")[0]);

    private static String GetCommandTarget(String command)
    {
        if (String.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        var assignmentIndex = command.IndexOf('=');
        return assignmentIndex >= 0
            ? command.Substring(0, assignmentIndex).Trim()
            : command.Trim();
    }
}
