namespace Loupedeck.VoiceMeeterPlugin.Actions.Bases
{
    using System.Collections.Concurrent;

    using Helpers;

    using Library.Voicemeeter;

    using Services;

    public abstract class SingleBaseAdjustment : PluginDynamicAdjustment
    {
        private readonly List<String> _actionParameters = [];
        private readonly List<IDisposable> _subscriptions = [];
        // Written by CreateCommands on a background thread while the SDK already reads it (images, presses).
        private readonly ConcurrentDictionary<String, VoiceMeeterStateManager.AdjustmentBinding> _bindings = new(StringComparer.Ordinal);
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
                var binding = this.VmService.StateManager.CreateAdjustmentBinding(this.IsStrip, cmd, this.Offset, hi, this.DisplayName, this.MinValue, this.MaxValue, this.ScaleFactor);
                this._bindings[parameterKey] = binding;
                lock (this._subscriptionGate)
                {
                    this._actionParameters.Add(parameterKey);
                }

                var groupName = this.VmService.StateManager.GetChannelLabel(this.IsStrip, hi + this.Offset);

                this.VmService.StateManager.RegisterAdjustmentTarget(binding);

                this.AddParameter(
                    parameterKey,
                    this.DisplayName,
                    $"{groupName} ({hi + 1 + this.Offset})"
                );
                this.SubscribeIfLoaded(parameterKey);
            }
        }

        // CreateCommands waits for Voicemeeter, so after boot it adds parameters long after OnLoad ran.
        // Whichever of the two comes second subscribes them. The gate only guards the bookkeeping: Subscribe
        // runs the callback right away, which calls into the SDK, so it must not run under the gate.
        private readonly Object _subscriptionGate = new();
        private Boolean _loaded;
        private readonly HashSet<String> _subscribed = new(StringComparer.Ordinal);

        private void SubscribeIfLoaded(String actionParameter)
        {
            lock (this._subscriptionGate)
            {
                if (!this._loaded || !this._subscribed.Add(actionParameter))
                {
                    return;
                }
            }

            if (!this._bindings.TryGetValue(actionParameter, out var binding))
            {
                return;
            }

            var subscription = this.VmService.StateManager.Subscribe(binding, () => this.AdjustmentValueChanged(actionParameter));
            lock (this._subscriptionGate)
            {
                if (this._loaded && this._subscribed.Contains(actionParameter))
                {
                    this._subscriptions.Add(subscription);
                    return;
                }
            }

            // Unloaded meanwhile.
            subscription?.Dispose();
        }

        protected override Boolean OnLoad()
        {
            if (!this.IsRealClass)
            {
                return base.OnLoad();
            }

            String[] existing;
            lock (this._subscriptionGate)
            {
                this._loaded = true;
                existing = this._actionParameters.ToArray();
            }

            foreach (var actionParameter in existing)
            {
                this.SubscribeIfLoaded(actionParameter);
            }

            return base.OnLoad();
        }

        protected override Boolean OnUnload()
        {
            if (!this.IsRealClass)
            {
                return base.OnUnload();
            }

            IDisposable[] subscriptions;
            lock (this._subscriptionGate)
            {
                this._loaded = false;
                subscriptions = this._subscriptions.ToArray();
                this._subscriptions.Clear();
                this._subscribed.Clear();
            }

            foreach (var subscription in subscriptions)
            {
                subscription?.Dispose();
            }

            return base.OnUnload();
        }

        protected override void RunCommand(String actionParameter)
        {
            if (!this.IsRealClass || String.IsNullOrEmpty(actionParameter))
            {
                return;
            }

            if (!this._bindings.TryGetValue(actionParameter, out var binding))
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

            if (!this._bindings.TryGetValue(actionParameter, out var binding))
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
            return this._bindings.TryGetValue(actionParameter, out var binding)
                ? this.VmService.StateManager.GetAdjustmentImage(binding, imageSize)
                : DrawingHelper.DrawOfflineImage(imageSize.GetDimension());
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) => this.GetAdjustmentImage(actionParameter, imageSize);

        protected override Double? GetAdjustmentMinValue(String actionParameter) => this.MinValue;

        protected override Double? GetAdjustmentMaxValue(String actionParameter) => this.MaxValue;

        private static String GetActionParameterName(Int32 stripNumber, String cmd) => $"VM-Strip{stripNumber}-{cmd}";

    }
}
