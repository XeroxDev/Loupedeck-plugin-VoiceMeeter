namespace Loupedeck.VoiceMeeterPlugin.Actions.Bases
{
    using System.Reactive.Linq;
    using System.Reactive.Subjects;
    using System.Text.RegularExpressions;

    using Extensions;

    using Helpers;

    using Library.Voicemeeter;

    using Services;

    using SkiaSharp;

    public abstract class BooleanBaseCommand : PluginMultistateDynamicCommand, IDisposable
    {
        private const Int32 SINGLE_ACTION_MARKER = Int32.MaxValue;
        private const Int32 CONNECTION_TIMEOUT_SECONDS = 30;
        private static readonly Regex ActionParamRegex = new(@"^VM-Strip(\d+)-(.+?)(\d+)$", RegexOptions.Compiled);

        private enum VMStates
        {
            Off,
            On
        }

        private Dictionary<Int32, Boolean[]> Actions { get; } = new();
        private VoiceMeeterService VmService { get; }
        private Boolean IsMultiAction { get; set; }
        private String Command { get; set; }
        private Subject<Boolean> OnDestroy { get; } = new();
        private Boolean IsStrip { get; }
        private Int32 Offset { get; set; }
        private SKColor ActiveColor { get; }
        private SKColor InactiveColor { get; }
        protected Boolean Loaded { get; set; }
        protected new Boolean IsEnabled { get; set; } = true;

        public BooleanBaseCommand(Boolean isStrip, SKColor? activeColor = null, SKColor? inactiveColor = null)
        {
            foreach (var state in Enum.GetValues(typeof(VMStates)))
            {
                this.AddState(state.ToString(), $"If the action is {state}");
            }

            this.IsStrip = isStrip;
            this.ActiveColor = activeColor ?? ColorHelper.Active;
            this.InactiveColor = inactiveColor ?? ColorHelper.Inactive;
            this.VmService = VoiceMeeterService.Instance;
        }

        public async Task CreateCommands(Int32 stripCount, String cmd, Int32 specialCount, Int32 offset,
            String displayName = null)
        {
            this.IsMultiAction = true;
            this.Command = cmd;
            this.Offset = offset;
            this.DisplayName = displayName ?? cmd;
            if (!await this.WaitForConnection())
            {
                PluginLog.Error($"Failed to connect to VoiceMeeter for {this.DisplayName}");
                this.IsEnabled = false;
                return;
            }

            for (var hi = 0; hi < stripCount; hi++)
            {
                this.Actions.Add(hi, new Boolean[specialCount]);
                for (var special = 1; special <= specialCount; special++)
                {
                    var groupName = this.GetGroupName(hi);
                    var actionName = this.GetActionName(hi);
                    this.AddParameter(
                        GetActionParameterName(hi, cmd, special),
                        $"{this.DisplayName}{special}",
                        $"{groupName} > {actionName}"
                    );
                }
            }

            this.GetNewSettings();
        }

        public async Task CreateCommands(Int32 stripCount, String cmd, Int32 offset, String displayName = null)
        {
            this.IsMultiAction = false;
            this.Command = cmd;
            this.Offset = offset;
            this.DisplayName = displayName ?? cmd;
            if (!await this.WaitForConnection())
            {
                PluginLog.Error($"Failed to connect to VoiceMeeter for {this.DisplayName}");
                this.IsEnabled = false;
                return;
            }

            this.Actions.Add(0, new Boolean[stripCount]);
            for (var hi = 0; hi < stripCount; hi++)
            {
                var groupName = this.GetGroupName(hi);
                var actionName = this.GetActionName(hi);
                this.AddParameter(
                    GetActionParameterName(hi, cmd),
                    this.DisplayName,
                    $"{groupName} > {actionName}"
                );
            }

            this.GetNewSettings();
        }

        private String GetGroupName(Int32 index)
        {
            if (this.IsStrip)
            {
                var hwCount = VoiceMeeterHelper.GetHardwareInputCount();
                return index < hwCount 
                    ? $"Hardware Input #{index + 1}" 
                    : $"Virtual Input #{index + 1 - hwCount}";
            }
            return $"Bus {(char)('A' + index)}";
        }

        private String GetActionName(Int32 index)
        {
            var label = Remote.GetTextParameter($"{(this.IsStrip ? "Strip" : "Bus")}[{index + this.Offset}].Label");
            return String.IsNullOrEmpty(label) ? this.GetGroupName(index) : label;
        }

        private async Task<Boolean> WaitForConnection()
        {
            var timeout = TimeSpan.FromSeconds(CONNECTION_TIMEOUT_SECONDS);
            var cts = new CancellationTokenSource(timeout);
            try
            {
                while (!this.VmService.Connected)
                {
                    if (cts.Token.IsCancellationRequested)
                    {
                        return false;
                    }
                    await Task.Delay(1000, cts.Token);
                }
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        private static String GetActionParameterName(Int32 stripNumber, String cmd, Int32? specialNumber = null) =>
            specialNumber == null ? $"VM-Strip{stripNumber}-{cmd}{SINGLE_ACTION_MARKER}" : $"VM-Strip{stripNumber}-{cmd}{specialNumber.Value}";


        private void GetNewSettings()
        {
            try
            {
                if (this.IsMultiAction)
                {
                    for (var hiIndex = 0; hiIndex < this.Actions.Count; hiIndex++)
                    {
                        for (var index = 1; index <= this.Actions[hiIndex].Length; index++)
                        {
                            this.UpdateState(hiIndex, index - 1, $"{(this.IsStrip ? "Strip" : "Bus")}[{hiIndex + this.Offset}].{this.Command}{index}", GetActionParameterName(hiIndex, this.Command, index));
                        }
                    }
                }
                else
                {
                    for (var index = 0; index < this.Actions[0].Length; index++)
                    {
                        this.UpdateState(0, index, $"{(this.IsStrip ? "Strip" : "Bus")}[{index + this.Offset}].{this.Command}", GetActionParameterName(index, this.Command));
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Error updating settings for {this.DisplayName}");
            }
        }

        private void UpdateState(Int32 mainIndex, Int32 arrayIndex, String parameter, String actionParameter)
        {
            var oldValue = this.Actions[mainIndex][arrayIndex];
            var newValue = (Int32)Remote.GetParameter(parameter) == 1;
            this.Actions[mainIndex][arrayIndex] = newValue;

            if (this.Loaded && oldValue != newValue)
            {
                this.SetCurrentState(actionParameter, newValue ? VMStates.On.ToInt() : VMStates.Off.ToInt());
                this.ActionImageChanged(actionParameter);
            }
        }

        protected override Boolean OnLoad()
        {
            this.Loaded = true;
            if (this.IsEnabled)
            {
                this.VmService.Parameters
                    .TakeUntil(this.OnDestroy)
                    .Subscribe(_ => this.GetNewSettings());
            }
            return base.OnLoad();
        }

        protected override Boolean OnUnload()
        {
            this.OnDestroy.OnNext(true);
            this.Dispose();
            return base.OnUnload();
        }

        public void Dispose()
        {
            this.OnDestroy?.Dispose();
            GC.SuppressFinalize(this);
        }

        protected override void RunCommand(String actionParameter)
        {
            if (!this.IsEnabled)
            {
                return;
            }

            try
            {
                this.GetButton(actionParameter, out var mainIndex, out var action, out var actionIndex);

                if (mainIndex == -1 || action == -1)
                {
                    return;
                }

                var state = this.Actions[mainIndex][actionIndex] ? VMStates.Off : VMStates.On;

                Remote.SetParameter(
                    this.IsMultiAction
                        ? $"{(this.IsStrip ? "Strip" : "Bus")}[{mainIndex + this.Offset}].{this.Command}{action}"
                        : $"{(this.IsStrip ? "Strip" : "Bus")}[{action + this.Offset}].{this.Command}",
                    state.ToInt());

                this.SetCurrentState(actionParameter, state.ToInt());
                this.ActionImageChanged(actionParameter);
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Error running command for {this.DisplayName}");
            }
        }

        protected override String GetCommandDisplayName(String actionParameter, Int32 state, PluginImageSize imageSize)
            => !this.IsEnabled || actionParameter == null ? null : $"{this.DisplayName}\n{(VMStates.On.CompareInt(state) ? "On" : "Off")}";

        protected override BitmapImage GetCommandImage(String actionParameter, Int32 state, PluginImageSize imageSize)
        {
            if (!this.IsEnabled)
            {
                return null;
            }

            try
            {
                this.GetButton(actionParameter, out var mainIndex, out var action, out _);

                if (mainIndex == -1 || action == -1)
                {
                    return null;
                }

                var actionString = this.IsMultiAction
                    ? $"{(this.IsStrip ? "Strip" : "Bus")}[{mainIndex + this.Offset}]"
                    : $"{(this.IsStrip ? "Strip" : "Bus")}[{action + this.Offset}]";
                var name = Remote.GetTextParameter($"{actionString}.Label");
                if (String.IsNullOrEmpty(name))
                {
                    name = this.IsMultiAction
                        ? $"{(this.IsStrip ? "Strip" : "Bus")} {mainIndex + 1 + this.Offset}"
                        : $"{(this.IsStrip ? "Strip" : "Bus")} {action + 1 + this.Offset}";
                }

                return DrawingHelper.DrawDefaultImage(this.IsMultiAction ? $"{this.DisplayName}{action}" : this.DisplayName, name, VMStates.On.CompareInt(state) ? this.ActiveColor : this.InactiveColor);
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Error getting command image for {this.DisplayName}");
                return null;
            }
        }

        private void GetButton(String actionParameter, out Int32 mainIndex, out Int32 action, out Int32 actionIndex)
        {
            var match = ActionParamRegex.Match(actionParameter);
            if (!match.Success || !Int32.TryParse(match.Groups[1].Value, out var stripNum) || !Int32.TryParse(match.Groups[3].Value, out var actionNum))
            {
                mainIndex = action = actionIndex = -1;
                return;
            }

            if (actionNum != SINGLE_ACTION_MARKER)
            {
                mainIndex = stripNum;
                action = actionNum;
                actionIndex = actionNum - 1;
            }
            else
            {
                mainIndex = 0;
                action = stripNum;
                actionIndex = stripNum;
            }
        }
    }
}
