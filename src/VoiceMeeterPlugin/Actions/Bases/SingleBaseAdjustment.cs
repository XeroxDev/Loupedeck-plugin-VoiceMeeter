namespace Loupedeck.VoiceMeeterPlugin.Actions.Bases
{
    using System.Collections.Concurrent;

    using Helpers;

    using Library.Voicemeeter;

    using Services;

    public abstract class SingleBaseAdjustment : PluginDynamicAdjustment
    {
        // Written by CreateCommands on a background thread while the SDK already reads it (images, presses).
        private readonly ConcurrentDictionary<String, VoiceMeeterStateManager.AdjustmentBinding> _bindings = new(StringComparer.Ordinal);
        private readonly OnDemandTargets _targets;
        private VoiceMeeterService VmService { get; }
        private Int32 Offset { get; set; }
        private Boolean IsStrip { get; }
        private Int32 MaxValue { get; }
        private Int32 MinValue { get; }
        private Int32 ScaleFactor { get; }
        public Boolean IsRealClass { get; set; }

        public SingleBaseAdjustment(Boolean hasRestart, Boolean isRealClass, Boolean isStrip, Int32 minValue = 0,
            Int32 maxValue = 10, Int32 scaleFactor = 1) : base(hasRestart)
        {
            base.IsWidget = true;
            this.IsRealClass = isRealClass;
            this.IsStrip = isStrip;

            this.MinValue = minValue;
            this.MaxValue = maxValue;
            this.ScaleFactor = scaleFactor;
            this._targets = new OnDemandTargets(this.RegisterTarget, this.SubscribeTarget, p => this.AdjustmentValueChanged(p));

            if (!this.IsRealClass)
            {
                return;
            }

            this.VmService = VoiceMeeterService.Instance;
        }

        public async Task CreateCommands(Int32 stripCount, String cmd, Int32 offset, String displayName = null)
        {
            this.Offset = offset;
            this.DisplayName = displayName ?? cmd;

            while (!this.VmService.Connected)
            {
                await Task.Delay(1000).ConfigureAwait(false);
            }

            for (var hi = 0; hi < stripCount; hi++)
            {
                var parameterKey = GetActionParameterName(hi, cmd);
                this._bindings[parameterKey] = this.VmService.StateManager.CreateAdjustmentBinding(this.IsStrip, cmd, this.Offset, hi, this.DisplayName, this.MinValue, this.MaxValue, this.ScaleFactor);

                var groupName = this.VmService.StateManager.GetChannelLabel(this.IsStrip, hi + this.Offset);
                this.AddParameter(
                    parameterKey,
                    this.DisplayName,
                    $"{groupName} ({hi + 1 + this.Offset})"
                );
            }

            this._targets.MarkReady();
        }

        private Boolean RegisterTarget(String actionParameter)
        {
            if (!this._bindings.TryGetValue(actionParameter, out var binding))
            {
                return false;
            }

            this.VmService.StateManager.RegisterAdjustmentTarget(binding);
            return true;
        }

        private IDisposable SubscribeTarget(String actionParameter) =>
            this._bindings.TryGetValue(actionParameter, out var binding)
                ? this.VmService.StateManager.Subscribe(binding, () => this.AdjustmentValueChanged(actionParameter))
                : null;

        protected override Boolean OnLoad()
        {
            if (this.IsRealClass)
            {
                this._targets.Load();
            }

            return base.OnLoad();
        }

        protected override Boolean OnUnload()
        {
            if (this.IsRealClass)
            {
                this._targets.Unload();
            }

            return base.OnUnload();
        }

        protected override void RunCommand(String actionParameter)
        {
            if (!this.IsRealClass || String.IsNullOrEmpty(actionParameter))
            {
                return;
            }

            if (!this._targets.Use(actionParameter) || !this._bindings.TryGetValue(actionParameter, out var binding))
            {
                return;
            }

            var snapshot = this.VmService.StateManager.GetChannelSnapshot(binding);
            if (snapshot is null)
            {
                return;
            }

            Remote.SetParameter(binding.Api, 0);
            this.VmService.StateManager.UpdateAdjustmentTargetState(binding, 0, snapshot.IsMuted, snapshot.Label);
            this.AdjustmentValueChanged(actionParameter);
        }

        protected override void ApplyAdjustment(String actionParameter, Int32 diff)
        {
            if (!this.IsRealClass || String.IsNullOrEmpty(actionParameter))
            {
                return;
            }

            if (!this._targets.Use(actionParameter) || !this._bindings.TryGetValue(actionParameter, out var binding))
            {
                return;
            }

            var snapshot = this.VmService.StateManager.GetChannelSnapshot(binding);
            if (snapshot is null)
            {
                return;
            }

            var newVal = (Int32)snapshot.Value + diff;
            if (newVal < this.MinValue)
            {
                newVal = this.MinValue;
            }
            else if (newVal > this.MaxValue)
            {
                newVal = this.MaxValue;
            }

            var normalizedValue = (Single)newVal / this.ScaleFactor;
            Remote.SetParameter(binding.Api, normalizedValue);
            // The snapshot holds the scaled value (see RefreshAdjustmentTarget), so store newVal, not the normalized one.
            this.VmService.StateManager.UpdateAdjustmentTargetState(binding, newVal, snapshot.IsMuted, snapshot.Label);
            this.AdjustmentValueChanged(actionParameter);
        }

        protected override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize)
        {
            if (!this.IsRealClass || String.IsNullOrEmpty(actionParameter))
            {
                return null;
            }

            // Parameters only exist once Voicemeeter connected for the first time.
            return this._targets.Use(actionParameter) && this._bindings.TryGetValue(actionParameter, out var binding)
                ? this.VmService.StateManager.GetAdjustmentImage(binding, imageSize)
                : DrawingHelper.DrawOfflineImage(imageSize.GetDimension());
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) => this.GetAdjustmentImage(actionParameter, imageSize);

        protected override Double? GetAdjustmentMinValue(String actionParameter) => this.MinValue;

        protected override Double? GetAdjustmentMaxValue(String actionParameter) => this.MaxValue;

        private static String GetActionParameterName(Int32 stripNumber, String cmd) => $"VM-Strip{stripNumber}-{cmd}";

    }
}
