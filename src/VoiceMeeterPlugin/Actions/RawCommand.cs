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

using Helpers;

using Library.Voicemeeter;

using Services;

using SkiaSharp;

public class RawCommand : MultistateActionEditorCommand
{
    private VoiceMeeterService VmService { get; }

    // One action instance serves every Raw Command on the device, so each binding (by StateKey) keeps its own
    // subscription and the action parameters of its button, which SetCurrentState needs. A binding whose button
    // was edited or removed keeps its subscription until unload; it only costs an occasional extra redraw.
    private readonly Dictionary<String, IDisposable> _subscriptions = new(StringComparer.Ordinal);
    private readonly Dictionary<String, ActionEditorActionParameters> _actionParameters = new(StringComparer.Ordinal);
    private readonly Object _subscriptionLock = new();

    // Redrawing repaints every Raw Command button, so a burst of changes is collapsed into one redraw.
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
        return base.OnLoad();
    }

    protected override Boolean OnUnload()
    {
        lock (this._subscriptionLock)
        {
            foreach (var subscription in this._subscriptions.Values)
            {
                subscription?.Dispose();
            }

            this._subscriptions.Clear();
            this._actionParameters.Clear();
        }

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
            if (RawScript.IsScript(binding.Api))
            {
                var script = RawScript.Build(binding.Api, ReadParameter);
                Remote.SetParameters(script);

                // Voicemeeter applies scripts asynchronously: reading the values back right away often still
                // returns the old ones, and the button flashed back until the next refresh. Derive the state from
                // what the script assigns instead; a script without readable assignments has no state.
                var expected = RawScript.ExpectedAfterRun(binding.Api, script, ReadParameter);
                if (expected.HasValue)
                {
                    this.VmService.StateManager.UpdateRawCommandState(binding, expected.Value);
                    this.SetCurrentState(actionParameters, expected.Value ? 1 : 0);
                }
            }
            else
            {
                if (Remote.TryGetBooleanParameter(binding.Api, out var currentValue))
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
        lock (this._subscriptionLock)
        {
            this._actionParameters[binding.StateKey] = actionParameters;
            if (this._subscriptions.ContainsKey(binding.StateKey))
            {
                return;
            }

            // Reserve the key first: Subscribe() calls back straight away, and that calls into the SDK.
            this._subscriptions[binding.StateKey] = null;
        }

        this.VmService.StateManager.RegisterRawCommandTarget(binding);
        var subscription = this.VmService.StateManager.Subscribe(binding, () => this.OnStateChanged(binding));

        lock (this._subscriptionLock)
        {
            this._subscriptions[binding.StateKey] = subscription;
        }
    }

    private void OnStateChanged(VoiceMeeterStateManager.RawCommandBinding binding)
    {
        ActionEditorActionParameters actionParameters;
        lock (this._subscriptionLock)
        {
            this._actionParameters.TryGetValue(binding.StateKey, out actionParameters);
        }

        if (actionParameters != null)
        {
            var state = this.VmService.StateManager.GetRawCommandState(binding);
            this.SetCurrentState(actionParameters, state ? 1 : 0);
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

    private static Boolean ReadParameter(String parameter, out Single value) => Remote.TryGetParameter(parameter, out value);
}
