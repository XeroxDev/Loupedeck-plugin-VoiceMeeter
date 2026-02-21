namespace Loupedeck.VoiceMeeterPlugin.Actions.Bases
{
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    using Extensions;

    using Helpers;

    using Library.Voicemeeter;

    using Services;

    public abstract class SingleBaseAdjustment : PluginDynamicAdjustment, IDisposable
    {
        private const Int32 CONNECTION_TIMEOUT_SECONDS = 30;

        private AdjustmentItem[] Actions { get; set; }
        private VoiceMeeterService VmService { get; }
        private String Command { get; set; }
        private Subject<Boolean> OnDestroy { get; } = new();
        private Int32 Offset { get; set; }
        private Boolean IsStrip { get; }
        private Int32 MaxValue { get; }
        private Int32 MinValue { get; }
        private Int32 ScaleFactor { get; }
        protected Boolean Loaded { get; set; }
        protected new Boolean IsEnabled { get; set; } = true;

        public SingleBaseAdjustment(Boolean hasRestart, Boolean isStrip, Int32 minValue = 0,
            Int32 maxValue = 10, Int32 scaleFactor = 1) : base(hasRestart)
        {
            this.IsStrip = isStrip;
            this.MinValue = minValue;
            this.MaxValue = maxValue;
            this.ScaleFactor = scaleFactor;
            this.VmService = VoiceMeeterService.Instance;
        }

        public async Task CreateCommands(Int32 stripCount, String cmd, Int32 offset, String displayName = null)
        {
            this.Command = cmd;
            this.Offset = offset;
            this.DisplayName = displayName ?? cmd;
            if (!await this.WaitForConnection())
            {
                PluginLog.Error($"Failed to connect to VoiceMeeter for {this.DisplayName}");
                this.IsEnabled = false;
                return;
            }

            this.Actions = new AdjustmentItem[stripCount];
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

        private static String GetActionParameterName(Int32 stripNumber, String cmd) => $"VM-Strip{stripNumber}-{cmd}";

        private void GetNewSettings()
        {
            try
            {
                for (var hiIndex = 0; hiIndex < this.Actions.Length; hiIndex++)
                {
                    var oldItem = this.Actions[hiIndex] ?? new AdjustmentItem();
                    var param = $"{(this.IsStrip ? "Strip" : "Bus")}[{hiIndex + this.Offset}]";

                    var newItem = new AdjustmentItem
                    {
                        Value = (Int32)(Remote.GetParameter($"{param}.{this.Command}") * this.ScaleFactor),
                        Name = Remote.GetTextParameter($"{param}.Label"),
                        IsMuted = Remote.GetParameter($"{param}.Mute") > 0,
                    };

                    this.Actions[hiIndex] = newItem;

                    if (this.Loaded && (oldItem.Value != newItem.Value || oldItem.Name != newItem.Name || oldItem.IsMuted != newItem.IsMuted))
                    {
                        this.AdjustmentValueChanged(GetActionParameterName(hiIndex, this.Command));
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Error updating settings for {this.DisplayName}");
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
            if (!this.IsEnabled || String.IsNullOrEmpty(actionParameter))
            {
                return;
            }

            try
            {
                var index = this.GetButton(actionParameter);

                if (index == -1)
                {
                    return;
                }

                Remote.SetParameter($"{(this.IsStrip ? "Strip" : "Bus")}[{index + this.Offset}].{this.Command}", 0);
                this.AdjustmentValueChanged(actionParameter);
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Error running command for {this.DisplayName}");
            }
        }

        protected override void ApplyAdjustment(String actionParameter, Int32 diff)
        {
            if (!this.IsEnabled || String.IsNullOrEmpty(actionParameter))
            {
                return;
            }

            try
            {
                var index = this.GetButton(actionParameter);

                if (index == -1 || this.Actions[index] is null)
                {
                    return;
                }

                var newVal = Math.Clamp(this.Actions[index].Value + diff, this.MinValue, this.MaxValue);

                Remote.SetParameter($"{(this.IsStrip ? "Strip" : "Bus")}[{index + this.Offset}].{this.Command}",
                    newVal / this.ScaleFactor);

                this.AdjustmentValueChanged(actionParameter);
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Error applying adjustment for {this.DisplayName}");
            }
        }

        protected override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize)
        {
            if (!this.IsEnabled || String.IsNullOrEmpty(actionParameter))
            {
                return null;
            }

            try
            {
                var index = this.GetButton(actionParameter);

                if (this.Actions[index] is null || index == -1)
                {
                    return base.GetAdjustmentImage(actionParameter, imageSize);
                }

                var (value, name, isMuted) = this.Actions[index];
                var backgroundColor = !isMuted ? this.Actions[index].Value > 0 ? ColorHelper.Danger : ColorHelper.Active : ColorHelper.Inactive;

                return DrawingHelper.DrawVolumeBar(imageSize, backgroundColor.ToBitmapColor(), BitmapColor.White, value, this.MinValue, this.MaxValue, this.ScaleFactor, this.Command, name);
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Error getting adjustment image for {this.DisplayName}");
                return null;
            }
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) => this.GetAdjustmentImage(actionParameter, imageSize);

        protected override Double? GetAdjustmentMinValue(String actionParameter) => this.MinValue;

        protected override Double? GetAdjustmentMaxValue(String actionParameter) => this.MaxValue;

        private Int32 GetButton(String actionParameter)
        {
            var number = actionParameter.Replace("VM-Strip", "").Replace($"-{this.Command}", "");

            if (Int32.TryParse(number, out var index))
            {
                return index;
            }
            else
            {
                return -1;
            }
        }

        private class AdjustmentItem
        {
            public Single Value { get; set; }
            public String Name { get; set; }
            public Boolean IsMuted { get; set; }

            public void Deconstruct(out Single value, out String name, out Boolean isMuted)
            {
                value = this.Value;
                name = this.Name;
                isMuted = this.IsMuted;
            }
        }
    }
}