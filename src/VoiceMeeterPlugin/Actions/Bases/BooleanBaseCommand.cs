namespace Loupedeck.VoiceMeeterPlugin.Actions.Bases
{
    using System.Collections.Concurrent;

    using Extensions;

    using Helpers;

    using Library.Voicemeeter;

    using Services;

    using SkiaSharp;

    public abstract class BooleanBaseCommand : PluginMultistateDynamicCommand
    {
        private enum VMStates
        {
            Off,
            On
        }

        // Suffix of single-action parameter ids. Saved actions store these ids, so the value must never change.
        private const Int32 SingleActionMarker = Int32.MaxValue;

        // Written by CreateCommands on a background thread while the SDK already reads it (images, presses).
        private readonly ConcurrentDictionary<String, VoiceMeeterStateManager.BooleanBinding> _bindings = new(StringComparer.Ordinal);
        private readonly OnDemandTargets _targets;
        private Boolean IsStrip { get; }
        private Int32 Offset { get; set; }
        private SKColor ActiveColor { get; }
        private SKColor InactiveColor { get; }
        private VoiceMeeterService VmService { get; }

        public BooleanBaseCommand(Boolean isStrip, SKColor? activeColor = null, SKColor? inactiveColor = null)
        {
            base.IsWidget = true;
            foreach (var state in Enum.GetValues(typeof(VMStates)))
            {
                this.AddState(state.ToString(), $"If the action is {state}");
            }

            this.IsStrip = isStrip;
            this.ActiveColor = activeColor ?? ColorHelper.Active;
            this.InactiveColor = inactiveColor ?? ColorHelper.Inactive;
            this._targets = new OnDemandTargets(this.RegisterTarget, this.SubscribeTarget, p => this.ActionImageChanged(p));

            this.VmService = VoiceMeeterService.Instance;
        }

        public async Task CreateCommands(Int32 stripCount, String cmd, Int32 specialCount, Int32 offset,
            String displayName = null)
        {
            this.Offset = offset;
            this.DisplayName = displayName ?? cmd;

            while (!this.VmService.Connected)
            {
                await Task.Delay(1000).ConfigureAwait(false);
            }

            for (var hi = 0; hi < stripCount; hi++)
            {
                for (var special = 1; special <= specialCount; special++)
                {
                    var key = GetActionParameterName(hi, cmd, special);
                    this._bindings[key] = this.VmService.StateManager.CreateBooleanBinding(this.IsStrip, true, cmd, offset, hi, special - 1, $"{this.DisplayName}{special}", this.ActiveColor, this.InactiveColor);

                    var groupName = this.VmService.StateManager.GetChannelGroupName(this.IsStrip, hi + this.Offset);
                    this.AddParameter(
                        key,
                        $"{this.DisplayName}{special}",
                        groupName
                    );
                }
            }

            this._targets.MarkReady();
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
                var key = GetActionParameterName(hi, cmd);
                this._bindings[key] = this.VmService.StateManager.CreateBooleanBinding(this.IsStrip, false, cmd, offset, 0, hi, this.DisplayName, this.ActiveColor, this.InactiveColor);

                var groupName = this.VmService.StateManager.GetChannelGroupName(this.IsStrip, hi + this.Offset);
                this.AddParameter(
                    key,
                    this.DisplayName,
                    groupName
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

            this.VmService.StateManager.RegisterBooleanTarget(binding);
            return true;
        }

        private IDisposable SubscribeTarget(String actionParameter)
        {
            if (!this._bindings.TryGetValue(actionParameter, out var binding))
            {
                return null;
            }

            return this.VmService.StateManager.Subscribe(binding, () =>
            {
                var snapshot = this.VmService.StateManager.GetChannelSnapshot(binding);
                if (snapshot != null)
                {
                    this.SetCurrentState(actionParameter, snapshot.IsOn ? VMStates.On.ToInt() : VMStates.Off.ToInt());
                }

                this.ActionImageChanged(actionParameter);
            });
        }

        protected override Boolean OnLoad()
        {
            this._targets.Load();
            this.VmService.StateManager.OfflineChanged += this.OnOfflineChanged;
            return base.OnLoad();
        }

        protected override Boolean OnUnload()
        {
            this.VmService.StateManager.OfflineChanged -= this.OnOfflineChanged;
            this._targets.Unload();
            return base.OnUnload();
        }

        // Buttons without a target yet (before the first connection) only learn about the placeholder here.
        private void OnOfflineChanged() => this.ActionImageChanged();

        protected override void RunCommand(String actionParameter)
        {
            if (!this._targets.Use(actionParameter) || !this._bindings.TryGetValue(actionParameter, out var binding))
            {
                return;
            }

            var snapshot = this.VmService.StateManager.GetChannelSnapshot(binding);
            var newState = snapshot is null || !snapshot.IsOn;
            Remote.SetParameter(binding.Api, newState ? 1 : 0);
            this.VmService.StateManager.UpdateBooleanTargetState(binding, newState);
            this.SetCurrentState(actionParameter, newState ? VMStates.On.ToInt() : VMStates.Off.ToInt());
            this.ActionImageChanged(actionParameter);
        }

        protected override String GetCommandDisplayName(String actionParameter, Int32 state, PluginImageSize imageSize)
        {
            // Before the first connect the parameter doesn't exist yet: let the SDK use its default name.
            return this._targets.Use(actionParameter) && this._bindings.TryGetValue(actionParameter, out var binding)
                ? this.VmService.StateManager.GetBooleanDisplayName(binding, state)
                : null;
        }

        protected override BitmapImage GetCommandImage(String actionParameter, Int32 state, PluginImageSize imageSize)
        {
            // Parameters only exist once Voicemeeter connected for the first time.
            if (!this._targets.Use(actionParameter) || !this._bindings.TryGetValue(actionParameter, out var binding))
            {
                return this.VmService.StateManager.IsOffline ? DrawingHelper.DrawOfflineImage() : null;
            }

            return this.VmService.StateManager.GetBooleanImage(binding, state);
        }

        private static String GetActionParameterName(Int32 stripNumber, String cmd, Int32? specialNumber = null) =>
            specialNumber == null ? $"VM-Strip{stripNumber}-{cmd}{SingleActionMarker}" : $"VM-Strip{stripNumber}-{cmd}{specialNumber.Value}";

    }
}
