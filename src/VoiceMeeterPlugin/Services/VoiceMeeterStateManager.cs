namespace Loupedeck.VoiceMeeterPlugin.Services
{
    using System.Diagnostics;
    using System.Globalization;

    using Extensions;
    using Helpers;

    using Library.Voicemeeter;

    using SkiaSharp;

    public sealed class VoiceMeeterStateManager : IDisposable
    {
        public abstract class BindingDescriptor
        {
            public String StateKey { get; init; }
        }

        public sealed class BooleanBinding : BindingDescriptor
        {
            public Boolean IsStrip { get; init; }
            public Boolean IsMultiAction { get; init; }
            public String Command { get; init; }
            public Int32 Offset { get; init; }
            public Int32 MainIndex { get; init; }
            public Int32 ActionIndex { get; init; }
            public String DisplayName { get; init; }
            public SKColor ActiveColor { get; init; }
            public SKColor InactiveColor { get; init; }
            public String Api { get; init; }
        }

        public sealed class AdjustmentBinding : BindingDescriptor
        {
            public Boolean IsStrip { get; init; }
            public String Command { get; init; }
            public Int32 Offset { get; init; }
            public Int32 ChannelIndex { get; init; }
            public String DisplayName { get; init; }
            public Int32 MinValue { get; init; }
            public Int32 MaxValue { get; init; }
            public Int32 ScaleFactor { get; init; }
            public String Api { get; init; }
        }

        public sealed class RawCommandBinding : BindingDescriptor
        {
            public String Name { get; init; }
            public String Api { get; init; }
            public String Target { get; init; }
            public SKColor OnColor { get; init; }
            public SKColor OffColor { get; init; }
        }

        public sealed class RawAdjustmentBinding : BindingDescriptor
        {
            public String Name { get; init; }
            public String Api { get; init; }
            public Single Steps { get; init; }
            public Int32 MinValue { get; init; }
            public Int32 MaxValue { get; init; }
            public SKColor BackgroundColor { get; init; }
            public SKColor ForegroundColor { get; init; }
        }

        public sealed class LevelBinding : BindingDescriptor
        {
            public String Name { get; init; }
            public LevelType LevelType { get; init; }
            public Int32[] ChannelNumbers { get; init; }
            public SKColor BackgroundColor { get; init; }

            /// <summary>Single bar colour; <c>null</c> uses the green/yellow/red level zones.</summary>
            public SKColor? BarColor { get; init; }
            public SKColor NameColor { get; init; }
        }

        private sealed class CallbackRegistration : IDisposable
        {
            private readonly Object _gate;
            private readonly List<Action> _callbacks;
            private readonly Action _callback;

            public CallbackRegistration(Object gate, List<Action> callbacks, Action callback)
            {
                this._gate = gate;
                this._callbacks = callbacks;
                this._callback = callback;
            }

            public void Dispose()
            {
                // Same lock as Subscribe() and NotifyChanged(), which read and copy this list.
                lock (this._gate)
                {
                    this._callbacks.Remove(this._callback);
                }
            }
        }

        /// <summary>
        /// Cached entry with its rendered images, keyed by state and size. Callers always get a copy of the cached image,
        /// so nothing they do with it (including disposing it) can affect the cache.
        /// </summary>
        public abstract class CachedSnapshot
        {
            private readonly Dictionary<String, BitmapImage> _renderedImages = new(StringComparer.Ordinal);

            public String Key { get; set; }

            internal BitmapImage GetOrRenderImage(String cacheKey, Func<BitmapImage> render)
            {
                if (!this._renderedImages.TryGetValue(cacheKey, out var image))
                {
                    image = render();
                    this._renderedImages[cacheKey] = image;
                }

                return image.Copy();
            }

            internal void InvalidateImages() => this._renderedImages.Clear();
        }

        public sealed class ChannelSnapshot : CachedSnapshot
        {
            public String Label { get; set; }
            public Single Value { get; set; }
            public Boolean IsMuted { get; set; }
            public Boolean IsOn { get; set; }
        }

        public sealed class RawCommandSnapshot : CachedSnapshot
        {
            public String Name { get; set; }
            public String Api { get; set; }
            public Boolean IsOn { get; set; }
            public SKColor OnColor { get; set; }
            public SKColor OffColor { get; set; }
        }

        public sealed class RawAdjustmentSnapshot : CachedSnapshot
        {
            public String Name { get; set; }
            public String Api { get; set; }
            public Single Steps { get; set; }
            public Single Value { get; set; }
            public Int32 MinValue { get; set; }
            public Int32 MaxValue { get; set; }
            public SKColor BackgroundColor { get; set; }
            public SKColor ForegroundColor { get; set; }
        }

        public sealed class LevelSnapshot : CachedSnapshot
        {
            public String Name { get; set; }
            public LevelType LevelType { get; set; }
            public Int32[] ChannelNumbers { get; set; }
            public Single[] Values { get; set; }
            public SKColor BackgroundColor { get; set; }
            public SKColor? BarColor { get; set; }
            public SKColor NameColor { get; set; }
        }

        private sealed class BooleanDefinition
        {
            public Boolean IsStrip { get; init; }
            public Boolean IsMultiAction { get; init; }
            public String Command { get; init; }
            public Int32 Offset { get; init; }
            public Int32 MainIndex { get; init; }
            public Int32 ActionIndex { get; init; }
            public String DisplayName { get; init; }
            public SKColor ActiveColor { get; init; }
            public SKColor InactiveColor { get; init; }
        }

        private sealed class AdjustmentDefinition
        {
            public Boolean IsStrip { get; init; }
            public String Command { get; init; }
            public Int32 Offset { get; init; }
            public Int32 ChannelIndex { get; init; }
            public String DisplayName { get; init; }
            public Int32 MinValue { get; init; }
            public Int32 MaxValue { get; init; }
            public Int32 ScaleFactor { get; init; }
        }

        private readonly object _gate = new();
        private readonly object _connectionGate = new();
        private readonly SemaphoreSlim _reconnectSignal = new(0, 1);
        private readonly TimeSpan _startupDirtyGrace = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan ReconnectMinDelay = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan ReconnectMaxDelay = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan StableSessionThreshold = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan WaitingLogInterval = TimeSpan.FromMinutes(5);
        private readonly Dictionary<String, List<Action>> _callbacks = new(StringComparer.Ordinal);
        private readonly Dictionary<String, BooleanDefinition> _booleanDefinitions = new(StringComparer.Ordinal);
        private readonly Dictionary<String, AdjustmentDefinition> _adjustmentDefinitions = new(StringComparer.Ordinal);
        private readonly Dictionary<String, ChannelSnapshot> _booleanSnapshots = new(StringComparer.Ordinal);
        private readonly Dictionary<String, ChannelSnapshot> _adjustmentSnapshots = new(StringComparer.Ordinal);
        private readonly Dictionary<String, RawCommandSnapshot> _rawCommandSnapshots = new(StringComparer.Ordinal);
        private readonly Dictionary<String, RawAdjustmentSnapshot> _rawAdjustmentSnapshots = new(StringComparer.Ordinal);
        private readonly Dictionary<String, LevelSnapshot> _levelSnapshots = new(StringComparer.Ordinal);
        private readonly RateLimitedLog _refreshFailureLog = new(TimeSpan.FromSeconds(60));

        // A level refresh includes the subscribers' callbacks; anything this slow holds up the next level poll.
        private static readonly TimeSpan SlowLevelRefreshThreshold = TimeSpan.FromMilliseconds(250);
        private readonly RateLimitedLog _slowLevelRefreshLog = new(TimeSpan.FromSeconds(30));

        // Channel names read during one RefreshFromParameters() pass, so each label is read once per pass rather than
        // once per binding. Only used under _gate; null outside a pass.
        private Dictionary<(Boolean IsStrip, Int32 Index), ChannelName> _refreshChannelNames;
        private Parameters _parameters;
        private Levels _levels;
        private IDisposable _parametersSubscription;
        private IDisposable _levelsSubscription;
        private IDisposable _remoteSession;
        private ClientApplication _application;
        private CancellationTokenSource _reconnectCts;
        private Task _reconnectTask;
        private volatile Boolean _connected;
        private DateTime _connectedAtUtc;
        private DateTime _lastStartupDirtyLogUtc;
        private Int32 _consecutiveDirtyFailures;
        private TimeSpan _lastSessionDuration;
        private Boolean _disposed;
        private readonly OfflineIndicator _offline;

        public VoiceMeeterStateManager() => this._offline = new OfflineIndicator(this.OnOfflineChanged);

        public Boolean Connected => this._connected;

        /// <summary>
        /// True once Voicemeeter has been unreachable for a few seconds (see <see cref="OfflineIndicator"/>): every
        /// image getter then returns the "VM offline" placeholder.
        /// </summary>
        public Boolean IsOffline => this._offline.IsOffline;

        /// <summary>
        /// Raised when <see cref="IsOffline"/> changes. Every subscribed target is notified as well; this is for
        /// buttons that have no target yet, such as built-in actions before the first connection.
        /// </summary>
        public event Action OfflineChanged;

        public async Task StartAsync(ClientApplication application)
        {
            PluginLog.Info("VM state manager: start requested");
            this.Stop();
            this._application = application;

            await this.TryConnectAsync().ConfigureAwait(false);

            this._reconnectCts = new CancellationTokenSource();
            this._reconnectTask = Task.Run(() => this.ReconnectLoopAsync(this._reconnectCts.Token));
            PluginLog.Info("VM state manager: reconnect loop started");
        }

        public void Stop()
        {
            PluginLog.Info("VM state manager: stop requested");
            this._reconnectCts?.Cancel();
            this._reconnectCts?.Dispose();
            this._reconnectCts = null;
            this._reconnectTask = null;

            this._application = null;
            this._connected = false;

            this.DisconnectSession(false);

            lock (this._gate)
            {
                this._callbacks.Clear();
                this._booleanDefinitions.Clear();
                this._adjustmentDefinitions.Clear();
                this._booleanSnapshots.Clear();
                this._adjustmentSnapshots.Clear();
                this._rawCommandSnapshots.Clear();
                this._rawAdjustmentSnapshots.Clear();
                this._levelSnapshots.Clear();
            }
        }

        private async Task<Boolean> TryConnectAsync()
        {
            if (this._disposed || this._connected)
            {
                return this._connected;
            }

            var application = this._application;
            if (application == null)
            {
                return false;
            }

            IDisposable remoteSession;
            try
            {
                remoteSession = await Remote.Initialize(RunVoicemeeterParam.None, application).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "VM connect: remote initialization threw");
                return false;
            }

            if (remoteSession == null)
            {
                return false;
            }

            lock (this._connectionGate)
            {
                if (this._disposed)
                {
                    remoteSession.Dispose();
                    return false;
                }

                if (this._connected)
                {
                    remoteSession.Dispose();
                    return true;
                }

                this._remoteSession?.Dispose();
                this._remoteSession = remoteSession;
                this._connected = true;
                this._connectedAtUtc = DateTime.UtcNow;
                this._lastStartupDirtyLogUtc = default;
                this._consecutiveDirtyFailures = 0;
                PluginLog.Info("VM connect: session established");

                this._parametersSubscription?.Dispose();
                this._parameters?.Dispose();
                this._parameters = new Parameters();
                this._parametersSubscription = this._parameters.Subscribe(
                    response => this.OnParametersPolled(response),
                    ex => this.OnPollerFaulted("parameters", ex),
                    () => PluginLog.Verbose("VM parameters: polling stopped"));
                PluginLog.Verbose("VM connect: parameter polling subscribed");

                this._levelsSubscription?.Dispose();
                this._levels?.Dispose();
                this._levels = new Levels();
                lock (this._gate)
                {
                    foreach (var snapshot in this._levelSnapshots.Values)
                    {
                        foreach (var channelNumber in snapshot.ChannelNumbers)
                        {
                            this._levels.AddChannel(new Levels.Channel { LevelType = snapshot.LevelType, ChannelNumber = channelNumber });
                        }
                    }
                }

                this._levelsSubscription = this._levels.Subscribe(
                    _ => this.RefreshFromLevels(),
                    ex => this.OnPollerFaulted("levels", ex),
                    () => PluginLog.Verbose("VM levels: polling stopped"));
                PluginLog.Verbose("VM connect: level polling subscribed");

                this._healthTimer?.Dispose();
                this._frozenLevels.Reset();
                this.MarkSessionActivity();
                this._healthTimer = new Timer(_ => this.CheckSessionHealth(), null, HealthCheckInterval, HealthCheckInterval);
            }

            this.RefreshAll();

            // After the refresh, so buttons that showed the offline placeholder redraw with current values.
            this._offline.Connected();
            return true;
        }

        private async Task ReconnectLoopAsync(CancellationToken cancellationToken)
        {
            var delay = ReconnectMinDelay;
            var failedAttempts = 0;
            var lastWaitingLogUtc = DateTime.MinValue;

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (this._connected)
                    {
                        PluginLog.Verbose("VM reconnect loop: waiting for reconnect signal");
                        await this._reconnectSignal.WaitAsync(cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    // A pending signal only means a session was lost; the backoff below decides when to retry.
                    while (this._reconnectSignal.Wait(0))
                    {
                    }

                    // Only a session that stayed up resets the backoff, so a connection that drops straight
                    // after connecting cannot turn into a tight reconnect loop.
                    if (this._lastSessionDuration >= StableSessionThreshold)
                    {
                        delay = ReconnectMinDelay;
                        this._lastSessionDuration = TimeSpan.Zero;
                    }
                    else
                    {
                        await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                        delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, ReconnectMaxDelay.Ticks));
                    }

                    if (await this.TryConnectAsync().ConfigureAwait(false))
                    {
                        PluginLog.Info($"VM reconnect loop: connected after {failedAttempts + 1} attempt(s)");
                        failedAttempts = 0;
                        continue;
                    }

                    failedAttempts++;
                    if (failedAttempts == 1 || DateTime.UtcNow - lastWaitingLogUtc >= WaitingLogInterval)
                    {
                        lastWaitingLogUtc = DateTime.UtcNow;
                        PluginLog.Info($"VM reconnect loop: Voicemeeter unavailable, retrying every {ReconnectMaxDelay.TotalSeconds:0}s at most (attempts={failedAttempts})");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown.
            }
        }

        /// <summary>
        /// A faulted poller never ticks again, so the session is dropped and the reconnect loop starts fresh pollers.
        /// </summary>
        private void OnPollerFaulted(String source, Exception ex)
        {
            PluginLog.Error(ex, $"VM {source}: polling faulted, reconnecting");
            this.DisconnectSession();
        }

        private void OnParametersPolled(Int32 response)
        {
            if (response < 0)
            {
                var connectedFor = DateTime.UtcNow - this._connectedAtUtc;
                var withinGrace = connectedFor < this._startupDirtyGrace;

                this._consecutiveDirtyFailures++;
                if (withinGrace)
                {
                    var shouldLog = this._lastStartupDirtyLogUtc == default || (DateTime.UtcNow - this._lastStartupDirtyLogUtc) >= TimeSpan.FromSeconds(5);
                    if (shouldLog)
                    {
                        this._lastStartupDirtyLogUtc = DateTime.UtcNow;
                        PluginLog.Verbose($"VM parameters: dirty poll returned {response} during startup grace ({connectedFor.TotalSeconds:0.0}s), ignoring");
                    }
                    return;
                }

                if (this._consecutiveDirtyFailures < 3)
                {
                    PluginLog.Verbose($"VM parameters: dirty poll returned {response}, consecutiveFailures={this._consecutiveDirtyFailures}, waiting for confirmation");
                    return;
                }

                PluginLog.Warning($"VM parameters: dirty poll returned {response}, disconnecting after {this._consecutiveDirtyFailures} consecutive failures");
                this.DisconnectSession();
                return;
            }

            if (this._consecutiveDirtyFailures > 0)
            {
                PluginLog.Verbose($"VM parameters: dirty poll recovered after {this._consecutiveDirtyFailures} consecutive failures");
            }

            this._consecutiveDirtyFailures = 0;
            if (response > 0)
            {
                this.MarkSessionActivity();
            }

            this.RefreshFromParameters();
        }

        // Session health: Voicemeeter can drop this client without any call failing (see FrozenLevelsDetector).
        // Sample every input and output level once a second, independent of which level buttons exist; channels
        // the running edition doesn't have just fail and read as 0.
        private static readonly TimeSpan HealthCheckInterval = TimeSpan.FromSeconds(1);
        private const Int32 HealthInputChannels = 34;  // Potato: 5 hardware strips x 2 + 3 virtual strips x 8
        private const Int32 HealthOutputChannels = 64; // Potato: 8 buses x 8
        private static readonly TimeSpan InactivityRelogin = TimeSpan.FromSeconds(60);
        private readonly FrozenLevelsDetector _frozenLevels = new(3);
        private Timer _healthTimer;
        private Int32 _healthCheckRunning;
        private Int64 _lastActivityTicks;

        // Any sign of life from Voicemeeter: levels moved or the dirty flag fired.
        private void MarkSessionActivity() => Interlocked.Exchange(ref this._lastActivityTicks, DateTime.UtcNow.Ticks);

        // Swaps the login under a running session: no disconnect, so buttons keep their state.
        private void ReloginQuietly()
        {
            Int32 result;
            lock (this._connectionGate)
            {
                if (!this._connected)
                {
                    return;
                }

                PluginLog.Verbose("VM health: logging in again");
                result = RemoteWrapper.Relogin();
                this._connectedAtUtc = DateTime.UtcNow; // the dirty poll gets its startup grace again
                this._frozenLevels.Reset();
                this.MarkSessionActivity();
            }

            if (result != (Int32)LoginResponse.Ok && result != (Int32)LoginResponse.AlreadyLoggedIn)
            {
                PluginLog.Warning($"VM health: login again failed with {(LoginResponse)result}, reconnecting");
                this.DisconnectSession();
                return;
            }

            // Changes made while the session was dropped never raised the dirty flag.
            this.RefreshFromParameters();
        }

        private void CheckSessionHealth()
        {
            if (!this._connected || Interlocked.Exchange(ref this._healthCheckRunning, 1) == 1)
            {
                return;
            }

            try
            {
                var levels = new Single[HealthInputChannels + HealthOutputChannels];
                for (var i = 0; i < levels.Length; i++)
                {
                    var (type, channel) = i < HealthInputChannels
                        ? (LevelType.PreFaderInput, i)
                        : (LevelType.Output, i - HealthInputChannels);
                    var value = 0f;
                    levels[i] = RemoteWrapper.GetLevel((Int32)type, channel, ref value) == 0 ? value : 0f;
                }

                switch (this._frozenLevels.Sample(levels))
                {
                    case FrozenLevelsDetector.Result.Frozen:
                        PluginLog.Warning("VM health: levels frozen, Voicemeeter dropped the session");
                        this.ReloginQuietly();
                        return;

                    case FrozenLevelsDetector.Result.Changed:
                        this.MarkSessionActivity();
                        return;
                }

                // Nothing moved and nothing changed for a while: either everything is silent, or the session
                // was dropped while it was. Can't tell which, so log in again; a live session doesn't notice.
                var idle = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - Interlocked.Read(ref this._lastActivityTicks));
                if (idle >= InactivityRelogin)
                {
                    PluginLog.Verbose($"VM health: no activity for {idle.TotalSeconds:0}s");
                    this.ReloginQuietly();
                }
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "VM health: check failed");
            }
            finally
            {
                Volatile.Write(ref this._healthCheckRunning, 0);
            }
        }

        private void DisconnectSession(Boolean signalReconnect = true)
        {
            var wasConnected = false;

            lock (this._connectionGate)
            {
                wasConnected = this._connected;
                this._lastSessionDuration = wasConnected ? DateTime.UtcNow - this._connectedAtUtc : TimeSpan.Zero;
                this._connected = false;
                this._connectedAtUtc = default;
                this._lastStartupDirtyLogUtc = default;
                this._consecutiveDirtyFailures = 0;

                this._healthTimer?.Dispose();
                this._healthTimer = null;

                this._parametersSubscription?.Dispose();
                this._parametersSubscription = null;

                this._levelsSubscription?.Dispose();
                this._levelsSubscription = null;

                this._parameters?.Dispose();
                this._parameters = null;

                this._levels?.Dispose();
                this._levels = null;

                this._remoteSession?.Dispose();
                this._remoteSession = null;
            }

            if (signalReconnect && wasConnected)
            {
                // Shows the offline placeholder unless the reconnect succeeds within its delay.
                this._offline.Disconnected();
                PluginLog.Warning($"VM disconnect: session lost after {this._lastSessionDuration.TotalSeconds:0.0}s, signaling reconnect");
                this.SignalReconnect();
            }
            else if (wasConnected)
            {
                PluginLog.Info("VM disconnect: session stopped");
            }
        }

        private void SignalReconnect()
        {
            try
            {
                if (this._reconnectSignal.CurrentCount == 0)
                {
                    PluginLog.Verbose("VM reconnect: signal raised");
                    this._reconnectSignal.Release();
                }
            }
            catch
            {
                // ignored
            }
        }

        public IDisposable Subscribe(String key, Action callback)
        {
            var shouldInvokeImmediately = false;
            IDisposable registration;
            lock (this._gate)
            {
                if (!this._callbacks.TryGetValue(key, out var callbacks))
                {
                    callbacks = [];
                    this._callbacks[key] = callbacks;
                }

                if (!callbacks.Contains(callback))
                {
                    callbacks.Add(callback);
                }

                shouldInvokeImmediately = this.HasSnapshot(key);
                registration = new CallbackRegistration(this._gate, callbacks, callback);
            }

            if (shouldInvokeImmediately)
            {
                callback();
            }

            return registration;
        }

        public IDisposable Subscribe(BindingDescriptor binding, Action callback) => binding == null ? null : this.Subscribe(binding.StateKey, callback);

        private static String BuildBooleanKey(String api) => $"boolean:{NormalizeKey(api)}";

        private static String BuildAdjustmentKey(String api) => $"adjustment:{NormalizeKey(api)}";

        private static String BuildLevelKey(String name, LevelType levelType, Int32[] channelNumbers, SKColor backgroundColor, SKColor? barColor, SKColor nameColor) =>
            $"level:{BuildLevelConfig(name, backgroundColor, barColor, nameColor)}:{levelType}:{String.Join(",", channelNumbers)}";

        private static String BuildRawCommandKey(String name, String api, SKColor onColor, SKColor offColor) =>
            $"raw-command:{BuildRawCommandConfig(name, onColor, offColor)}:{String.Join(";", RawScript.SplitCommands(api))}";

        private static String BuildRawAdjustmentKey(String name, String api, Single steps, Int32 minValue, Int32 maxValue, SKColor backgroundColor, SKColor foregroundColor) =>
            $"raw-adjustment:{BuildRawAdjustmentConfig(name, steps, minValue, maxValue, backgroundColor, foregroundColor)}:{NormalizeKey(api)}";

        public BooleanBinding CreateBooleanBinding(Boolean isStrip, Boolean isMultiAction, String command, Int32 offset, Int32 mainIndex, Int32 actionIndex, String displayName, SKColor activeColor, SKColor inactiveColor)
        {
            var api = isMultiAction
                ? $"{(isStrip ? "Strip" : "Bus")}[{mainIndex + offset}].{command}{actionIndex + 1}"
                : $"{(isStrip ? "Strip" : "Bus")}[{actionIndex + offset}].{command}";

            return new BooleanBinding
            {
                StateKey = BuildBooleanKey(api),
                IsStrip = isStrip,
                IsMultiAction = isMultiAction,
                Command = command,
                Offset = offset,
                MainIndex = mainIndex,
                ActionIndex = actionIndex,
                DisplayName = displayName,
                ActiveColor = activeColor,
                InactiveColor = inactiveColor,
                Api = api,
            };
        }

        public AdjustmentBinding CreateAdjustmentBinding(Boolean isStrip, String command, Int32 offset, Int32 channelIndex, String displayName, Int32 minValue, Int32 maxValue, Int32 scaleFactor)
        {
            var api = $"{(isStrip ? "Strip" : "Bus")}[{channelIndex + offset}].{command}";
            return new AdjustmentBinding
            {
                StateKey = BuildAdjustmentKey(api),
                IsStrip = isStrip,
                Command = command,
                Offset = offset,
                ChannelIndex = channelIndex,
                DisplayName = displayName,
                MinValue = minValue,
                MaxValue = maxValue,
                ScaleFactor = scaleFactor,
                Api = api,
            };
        }

        public RawCommandBinding CreateRawCommandBinding(String name, String api, SKColor onColor, SKColor offColor)
        {
            var normalizedApi = NormalizeRawCommandTarget(api);
            return new RawCommandBinding
            {
                StateKey = BuildRawCommandKey(name, api, onColor, offColor),
                Name = name,
                Api = api,
                Target = normalizedApi,
                OnColor = onColor,
                OffColor = offColor,
            };
        }

        public RawAdjustmentBinding CreateRawAdjustmentBinding(String name, String api, Single steps, Int32 minValue, Int32 maxValue, SKColor backgroundColor, SKColor foregroundColor)
        {
            return new RawAdjustmentBinding
            {
                StateKey = BuildRawAdjustmentKey(name, api, steps, minValue, maxValue, backgroundColor, foregroundColor),
                Name = name,
                Api = api,
                Steps = steps,
                MinValue = minValue,
                MaxValue = maxValue,
                BackgroundColor = backgroundColor,
                ForegroundColor = foregroundColor,
            };
        }

        public LevelBinding CreateLevelBinding(String name, LevelType levelType, Int32[] channelNumbers, SKColor backgroundColor, SKColor? barColor, SKColor nameColor)
        {
            return new LevelBinding
            {
                StateKey = BuildLevelKey(name, levelType, channelNumbers, backgroundColor, barColor, nameColor),
                Name = name,
                LevelType = levelType,
                ChannelNumbers = channelNumbers,
                BackgroundColor = backgroundColor,
                BarColor = barColor,
                NameColor = nameColor,
            };
        }

        private Boolean HasSnapshot(String key) =>
            this._booleanSnapshots.ContainsKey(key)
            || this._adjustmentSnapshots.ContainsKey(key)
            || this._rawCommandSnapshots.ContainsKey(key)
            || this._rawAdjustmentSnapshots.ContainsKey(key)
            || this._levelSnapshots.ContainsKey(key);

        public void RegisterBooleanTarget(String key, Boolean isStrip, Boolean isMultiAction, String command, Int32 offset, Int32 mainIndex, Int32 actionIndex, String displayName, SKColor activeColor, SKColor inactiveColor)
        {
            Boolean changed;
            lock (this._gate)
            {
                this._booleanDefinitions[key] = new BooleanDefinition
                {
                    IsStrip = isStrip,
                    IsMultiAction = isMultiAction,
                    Command = command,
                    Offset = offset,
                    MainIndex = mainIndex,
                    ActionIndex = actionIndex,
                    DisplayName = displayName,
                    ActiveColor = activeColor,
                    InactiveColor = inactiveColor,
                };
                changed = this.RefreshBooleanTarget(key, false);
            }

            if (changed)
            {
                this.NotifyChanged(key);
            }
        }

        public void RegisterAdjustmentTarget(String key, Boolean isStrip, String command, Int32 offset, Int32 channelIndex, String displayName, Int32 minValue, Int32 maxValue, Int32 scaleFactor)
        {
            Boolean changed;
            lock (this._gate)
            {
                this._adjustmentDefinitions[key] = new AdjustmentDefinition
                {
                    IsStrip = isStrip,
                    Command = command,
                    Offset = offset,
                    ChannelIndex = channelIndex,
                    DisplayName = displayName,
                    MinValue = minValue,
                    MaxValue = maxValue,
                    ScaleFactor = scaleFactor,
                };
                changed = this.RefreshAdjustmentTarget(key, false);
            }

            if (changed)
            {
                this.NotifyChanged(key);
            }
        }

        public void RegisterRawCommandTarget(String key, String name, String api, SKColor onColor, SKColor offColor)
        {
            Boolean changed;
            lock (this._gate)
            {
                this._rawCommandSnapshots[key] = new RawCommandSnapshot
                {
                    Key = key,
                    Name = name,
                    Api = api,
                    OnColor = onColor,
                    OffColor = offColor,
                };
                changed = this.RefreshRawCommandTarget(key, false);
            }

            if (changed)
            {
                this.NotifyChanged(key);
            }
        }

        public void RegisterRawAdjustmentTarget(String key, String name, String api, Single steps, Int32 minValue, Int32 maxValue, SKColor backgroundColor, SKColor foregroundColor)
        {
            Boolean changed;
            lock (this._gate)
            {
                this._rawAdjustmentSnapshots[key] = new RawAdjustmentSnapshot
                {
                    Key = key,
                    Name = name,
                    Api = api,
                    Steps = steps,
                    MinValue = minValue,
                    MaxValue = maxValue,
                    BackgroundColor = backgroundColor,
                    ForegroundColor = foregroundColor,
                };
                changed = this.RefreshRawAdjustmentTarget(key, false);
            }

            if (changed)
            {
                this.NotifyChanged(key);
            }
        }

        /// <summary>Stops polling a Raw Command target no button uses any more. Its subscriptions must be disposed first.</summary>
        public void UnregisterRawCommandTarget(String key)
        {
            lock (this._gate)
            {
                this._rawCommandSnapshots.Remove(key);
                this.RemoveEmptyCallbacks(key);
            }
        }

        /// <summary>Stops polling a Raw Adjustment target no button uses any more. Its subscriptions must be disposed first.</summary>
        public void UnregisterRawAdjustmentTarget(String key)
        {
            lock (this._gate)
            {
                this._rawAdjustmentSnapshots.Remove(key);
                this.RemoveEmptyCallbacks(key);
            }
        }

        // Called under _gate, which also guards every callback list.
        private void RemoveEmptyCallbacks(String key)
        {
            if (this._callbacks.TryGetValue(key, out var callbacks) && callbacks.Count == 0)
            {
                this._callbacks.Remove(key);
            }
        }

        public void RegisterLevelTarget(String key, String name, LevelType levelType, Int32[] channelNumbers, SKColor backgroundColor, SKColor? barColor, SKColor nameColor)
        {
            Boolean changed;
            lock (this._gate)
            {
                this._levelSnapshots[key] = new LevelSnapshot
                {
                    Key = key,
                    Name = name,
                    LevelType = levelType,
                    ChannelNumbers = channelNumbers,
                    Values = new Single[channelNumbers.Length],
                    BackgroundColor = backgroundColor,
                    BarColor = barColor,
                    NameColor = nameColor,
                };
                changed = this.RefreshLevelTarget(key, false);
            }

            foreach (var channelNumber in channelNumbers)
            {
                this.AddLevelChannel(levelType, channelNumber);
            }

            if (changed)
            {
                this.NotifyChanged(key);
            }
        }

        /// <summary>
        /// The level poller only reads the channels it has been given and only notifies when one of them changes,
        /// so every level binding has to register its channel or its button never updates after connecting.
        /// </summary>
        private void AddLevelChannel(LevelType levelType, Int32 channelNumber)
        {
            lock (this._connectionGate)
            {
                this._levels?.AddChannel(new Levels.Channel { LevelType = levelType, ChannelNumber = channelNumber });
            }
        }

        public void RegisterBooleanTarget(BooleanBinding binding) =>
            this.RegisterBooleanTarget(binding.StateKey, binding.IsStrip, binding.IsMultiAction, binding.Command, binding.Offset, binding.MainIndex, binding.ActionIndex, binding.DisplayName, binding.ActiveColor, binding.InactiveColor);

        public void RegisterAdjustmentTarget(AdjustmentBinding binding) =>
            this.RegisterAdjustmentTarget(binding.StateKey, binding.IsStrip, binding.Command, binding.Offset, binding.ChannelIndex, binding.DisplayName, binding.MinValue, binding.MaxValue, binding.ScaleFactor);

        public void RegisterRawCommandTarget(RawCommandBinding binding) =>
            this.RegisterRawCommandTarget(binding.StateKey, binding.Name, binding.Api, binding.OnColor, binding.OffColor);

        public void RegisterRawAdjustmentTarget(RawAdjustmentBinding binding) =>
            this.RegisterRawAdjustmentTarget(binding.StateKey, binding.Name, binding.Api, binding.Steps, binding.MinValue, binding.MaxValue, binding.BackgroundColor, binding.ForegroundColor);

        public void RegisterLevelTarget(LevelBinding binding) =>
            this.RegisterLevelTarget(binding.StateKey, binding.Name, binding.LevelType, binding.ChannelNumbers, binding.BackgroundColor, binding.BarColor, binding.NameColor);

        public ChannelSnapshot GetChannelSnapshot(String key)
        {
            lock (this._gate)
            {
                return this._booleanSnapshots.TryGetValue(key, out var booleanSnapshot)
                    ? booleanSnapshot
                : this._adjustmentSnapshots.TryGetValue(key, out var adjustmentSnapshot)
                        ? adjustmentSnapshot
                        : null;
            }
        }

        public ChannelSnapshot GetChannelSnapshot(BindingDescriptor binding) => binding == null ? null : this.GetChannelSnapshot(binding.StateKey);

        public String GetChannelGroupName(Boolean isStrip, Int32 channelIndex)
        {
            lock (this._gate)
            {
                return this.ReadChannelName(isStrip, channelIndex).GroupName;
            }
        }

        public String GetBooleanDisplayName(String key, Int32 state)
        {
            lock (this._gate)
            {
                if (!this._booleanSnapshots.TryGetValue(key, out var snapshot))
                {
                    return null;
                }

                return $"{this._booleanDefinitions[key].DisplayName}\n{(state == 1 ? "On" : "Off")}";
            }
        }

        public String GetBooleanDisplayName(BooleanBinding binding, Int32 state) => binding == null ? null : this.GetBooleanDisplayName(binding.StateKey, state);

        public BitmapImage GetBooleanImage(String key, Int32 state, String parameterName = null)
        {
            if (this._offline.IsOffline)
            {
                return DrawingHelper.DrawOfflineImage();
            }

            lock (this._gate)
            {
                if (!this._booleanSnapshots.TryGetValue(key, out var snapshot))
                {
                    return null;
                }

                var definition = this._booleanDefinitions[key];
                return snapshot.GetOrRenderImage($"{state}:{parameterName ?? "default"}", () => DrawingHelper.DrawDefaultImage(
                    definition.DisplayName,
                    snapshot.Label,
                    state == 1 ? definition.ActiveColor : definition.InactiveColor));
            }
        }

        public BitmapImage GetBooleanImage(BooleanBinding binding, Int32 state, String parameterName = null) => binding == null ? null : this.GetBooleanImage(binding.StateKey, state, parameterName);

        public BitmapImage GetAdjustmentImage(String key, PluginImageSize imageSize)
        {
            if (this._offline.IsOffline)
            {
                return DrawingHelper.DrawOfflineImage(imageSize.GetDimension());
            }

            lock (this._gate)
            {
                if (!this._adjustmentSnapshots.TryGetValue(key, out var snapshot))
                {
                    return null;
                }

                var definition = this._adjustmentDefinitions[key];
                var backgroundColor = snapshot.IsMuted
                    ? ColorHelper.Inactive
                    : snapshot.Value > 0
                        ? ColorHelper.Danger
                        : definition.IsStrip
                            ? ColorHelper.Active
                            : ColorHelper.Inactive;

                return snapshot.GetOrRenderImage(imageSize.ToString(), () => DrawingHelper.DrawVolumeBar(
                    imageSize,
                    backgroundColor.ToBitmapColor(),
                    BitmapColor.White,
                    snapshot.Value,
                    definition.MinValue,
                    definition.MaxValue,
                    definition.ScaleFactor,
                    definition.Command,
                    snapshot.Label));
            }
        }

        public BitmapImage GetAdjustmentImage(AdjustmentBinding binding, PluginImageSize imageSize) => binding == null ? null : this.GetAdjustmentImage(binding.StateKey, imageSize);

        public BitmapImage GetRawCommandImage(String key)
        {
            if (this._offline.IsOffline)
            {
                return DrawingHelper.DrawOfflineImage();
            }

            lock (this._gate)
            {
                if (!this._rawCommandSnapshots.TryGetValue(key, out var snapshot))
                {
                    return null;
                }

                return snapshot.GetOrRenderImage("default", () =>
                    DrawingHelper.DrawDefaultImage(snapshot.Name, String.Empty, snapshot.IsOn ? snapshot.OnColor : snapshot.OffColor));
            }
        }

        public BitmapImage GetRawCommandImage(RawCommandBinding binding) => binding == null ? null : this.GetRawCommandImage(binding.StateKey);

        /// <summary>
        /// Renders a Raw Adjustment at <paramref name="dim"/> pixels square (the button's size; clamped to 16-256),
        /// so it isn't scaled up from a small image.
        /// </summary>
        public BitmapImage GetRawAdjustmentImage(String key, Int32 dim = DefaultRawAdjustmentDimension)
        {
            dim = Math.Clamp(dim, 16, 256);
            if (this._offline.IsOffline)
            {
                return DrawingHelper.DrawOfflineImage(dim);
            }

            lock (this._gate)
            {
                if (!this._rawAdjustmentSnapshots.TryGetValue(key, out var snapshot))
                {
                    return null;
                }

                var rounded = (Single)Math.Round(snapshot.Value, GetDecimalPlaces(snapshot.Steps));
                return snapshot.GetOrRenderImage(dim.ToString(CultureInfo.InvariantCulture), () => DrawingHelper.DrawVolumeBar(
                    dim,
                    snapshot.BackgroundColor.ToBitmapColor(),
                    snapshot.ForegroundColor.ToBitmapColor(),
                    rounded,
                    snapshot.MinValue,
                    snapshot.MaxValue,
                    1,
                    String.Empty,
                    snapshot.Name));
            }
        }

        public BitmapImage GetRawAdjustmentImage(RawAdjustmentBinding binding, Int32 dim = DefaultRawAdjustmentDimension) => binding == null ? null : this.GetRawAdjustmentImage(binding.StateKey, dim);

        // The size Raw Adjustments were always drawn at (PluginImageSize.Width60)
        private const Int32 DefaultRawAdjustmentDimension = 50;

        public Single GetRawAdjustmentValue(String key)
        {
            lock (this._gate)
            {
                return this._rawAdjustmentSnapshots.TryGetValue(key, out var snapshot) ? snapshot.Value : 0;
            }
        }

        public Single GetRawAdjustmentValue(RawAdjustmentBinding binding) => binding == null ? 0 : this.GetRawAdjustmentValue(binding.StateKey);

        public Boolean GetRawCommandState(String key)
        {
            lock (this._gate)
            {
                return this._rawCommandSnapshots.TryGetValue(key, out var snapshot) && snapshot.IsOn;
            }
        }

        public Boolean GetRawCommandState(RawCommandBinding binding) => binding != null && this.GetRawCommandState(binding.StateKey);

        public LevelSnapshot GetLevelSnapshot(String key)
        {
            lock (this._gate)
            {
                return this._levelSnapshots.TryGetValue(key, out var snapshot) ? snapshot : null;
            }
        }

        public LevelSnapshot GetLevelSnapshot(LevelBinding binding) => binding == null ? null : this.GetLevelSnapshot(binding.StateKey);

        public String GetLevelDisplayName(String key)
        {
            lock (this._gate)
            {
                if (!this._levelSnapshots.TryGetValue(key, out var snapshot))
                {
                    return null;
                }

                var peak = snapshot.Values.Length == 0 ? 0 : snapshot.Values.Max();
                var db = LevelMeterRenderer.LinearToDb(peak);
                return db <= LevelMeterRenderer.MinDb ? $"{snapshot.Name} - silent" : $"{snapshot.Name} - {db:0} dB";
            }
        }

        public String GetLevelDisplayName(LevelBinding binding) => binding == null ? null : this.GetLevelDisplayName(binding.StateKey);

        public BitmapImage GetLevelImage(String key, Int32 width, Int32 height)
        {
            if (this._offline.IsOffline)
            {
                return DrawingHelper.DrawOfflineImage(Math.Clamp(Math.Min(width, height), 16, 256));
            }

            lock (this._gate)
            {
                if (!this._levelSnapshots.TryGetValue(key, out var snapshot))
                {
                    return null;
                }

                return snapshot.GetOrRenderImage($"{width}x{height}", () => LevelMeterRenderer.Render(
                    snapshot.Values,
                    snapshot.Name,
                    width,
                    height,
                    snapshot.BackgroundColor.ToBitmapColor(),
                    snapshot.BarColor?.ToBitmapColor(),
                    snapshot.NameColor.ToBitmapColor()));
            }
        }

        public BitmapImage GetLevelImage(LevelBinding binding, Int32 width, Int32 height) => binding == null ? null : this.GetLevelImage(binding.StateKey, width, height);

        public void UpdateBooleanTargetState(String key, Boolean isOn)
        {
            lock (this._gate)
            {
                if (!this._booleanSnapshots.TryGetValue(key, out var snapshot))
                {
                    return;
                }

                if (snapshot.IsOn == isOn)
                {
                    return;
                }

                snapshot.IsOn = isOn;
                snapshot.InvalidateImages();
            }

            this.NotifyChanged(key);
        }

        public void UpdateBooleanTargetState(BooleanBinding binding, Boolean isOn) => this.UpdateBooleanTargetState(binding?.StateKey, isOn);

        public void UpdateAdjustmentTargetState(String key, Single value, Boolean isMuted, String label = null)
        {
            lock (this._gate)
            {
                if (!this._adjustmentSnapshots.TryGetValue(key, out var snapshot))
                {
                    return;
                }

                if (snapshot.Value == value && snapshot.IsMuted == isMuted && snapshot.Label == label)
                {
                    return;
                }

                snapshot.Value = value;
                snapshot.IsMuted = isMuted;
                if (!String.IsNullOrEmpty(label))
                {
                    snapshot.Label = label;
                }

                snapshot.InvalidateImages();
            }

            this.NotifyChanged(key);
        }

        public void UpdateAdjustmentTargetState(AdjustmentBinding binding, Single value, Boolean isMuted, String label = null) => this.UpdateAdjustmentTargetState(binding?.StateKey, value, isMuted, label);

        public void UpdateRawCommandState(String key, Boolean isOn)
        {
            lock (this._gate)
            {
                if (!this._rawCommandSnapshots.TryGetValue(key, out var snapshot))
                {
                    return;
                }

                if (snapshot.IsOn == isOn)
                {
                    return;
                }

                snapshot.IsOn = isOn;
                snapshot.InvalidateImages();
            }

            this.NotifyChanged(key);
        }

        public void UpdateRawCommandState(RawCommandBinding binding, Boolean isOn) => this.UpdateRawCommandState(binding?.StateKey, isOn);

        public void UpdateRawAdjustmentState(String key, Single value)
        {
            lock (this._gate)
            {
                if (!this._rawAdjustmentSnapshots.TryGetValue(key, out var snapshot))
                {
                    return;
                }

                if (snapshot.Value == value)
                {
                    return;
                }

                snapshot.Value = value;
                snapshot.InvalidateImages();
            }

            this.NotifyChanged(key);
        }

        public void UpdateRawAdjustmentState(RawAdjustmentBinding binding, Single value) => this.UpdateRawAdjustmentState(binding?.StateKey, value);

        private void RefreshAll()
        {
            PluginLog.Verbose("VM sync: refreshing parameters");
            this.RefreshFromParameters();
            PluginLog.Verbose("VM sync: refreshing levels");
            this.RefreshFromLevels();
        }

        private void RefreshFromParameters()
        {
            if (!this._connected)
            {
                return;
            }

            try
            {
                List<String> changedKeys = [];

                lock (this._gate)
                {
                    this._refreshChannelNames = [];
                    try
                    {
                        this.RefreshParameterTargets(changedKeys);
                    }
                    finally
                    {
                        this._refreshChannelNames = null;
                    }
                }

                if (changedKeys.Count > 0)
                {
                    this.NotifyChanged(changedKeys);
                }
            }
            catch (Exception ex)
            {
                this.HandleRefreshFailure("parameters", ex);
            }
        }

        private void RefreshParameterTargets(List<String> changedKeys)
        {
            foreach (var key in this._booleanDefinitions.Keys.ToArray())
            {
                if (this.RefreshBooleanTarget(key, false))
                {
                    changedKeys.Add(key);
                }
            }

            foreach (var key in this._adjustmentDefinitions.Keys.ToArray())
            {
                if (this.RefreshAdjustmentTarget(key, false))
                {
                    changedKeys.Add(key);
                }
            }

            foreach (var key in this._rawCommandSnapshots.Keys.ToArray())
            {
                if (this.RefreshRawCommandTarget(key, false))
                {
                    changedKeys.Add(key);
                }
            }

            foreach (var key in this._rawAdjustmentSnapshots.Keys.ToArray())
            {
                if (this.RefreshRawAdjustmentTarget(key, false))
                {
                    changedKeys.Add(key);
                }
            }
        }

        private void RefreshFromLevels()
        {
            if (!this._connected)
            {
                return;
            }

            var startedAt = Stopwatch.GetTimestamp();
            try
            {
                List<String> changedKeys = [];

                lock (this._gate)
                {
                    foreach (var key in this._levelSnapshots.Keys.ToArray())
                    {
                        if (this.RefreshLevelTarget(key, false))
                        {
                            changedKeys.Add(key);
                        }
                    }
                }

                if (changedKeys.Count > 0)
                {
                    this.NotifyChanged(changedKeys);
                }
            }
            catch (Exception ex)
            {
                this.HandleRefreshFailure("levels", ex);
            }

            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            if (elapsed >= SlowLevelRefreshThreshold)
            {
                this._slowLevelRefreshLog.Warning($"VM levels: refresh took {elapsed.TotalMilliseconds:0} ms");
            }
        }

        /// <summary>
        /// Drops the session only when Voicemeeter is really unreachable; any other failure (e.g. a faulty callback)
        /// is logged, rate limited, and the session is kept.
        /// </summary>
        private void HandleRefreshFailure(String source, Exception ex)
        {
            if (!Remote.IsServerAvailable())
            {
                PluginLog.Warning(ex, $"VM sync: {source} refresh failed and Voicemeeter is unreachable");
                this.DisconnectSession();
                return;
            }

            this._refreshFailureLog.Warning(ex, $"VM sync: {source} refresh failed, keeping session");
        }

        private Boolean RefreshBooleanTarget(String key, Boolean notify = true)
        {
            if (!this._connected)
            {
                return false;
            }

            if (!this._booleanDefinitions.TryGetValue(key, out var definition))
            {
                return false;
            }

            var snapshot = this._booleanSnapshots.TryGetValue(key, out var existing)
                ? existing
                : new ChannelSnapshot { Key = key };

            var parameter = this.GetBooleanParameter(definition);
            var value = Remote.TryGetBooleanParameter(parameter, out var isOn) && isOn;
            var label = this.ReadChannelName(definition.IsStrip, definition.IsMultiAction ? definition.MainIndex + definition.Offset : definition.ActionIndex + definition.Offset).ShortName;

            if (snapshot.IsOn == value && snapshot.Label == label)
            {
                return false;
            }

            snapshot.IsOn = value;
            snapshot.Label = label;
            snapshot.Value = value ? 1 : 0;
            snapshot.IsMuted = false;
            snapshot.InvalidateImages();
            this._booleanSnapshots[key] = snapshot;

            if (notify)
            {
                this.NotifyChanged(key);
            }

            return true;
        }

        private Boolean RefreshAdjustmentTarget(String key, Boolean notify = true)
        {
            if (!this._connected)
            {
                return false;
            }

            if (!this._adjustmentDefinitions.TryGetValue(key, out var definition))
            {
                return false;
            }

            var snapshot = this._adjustmentSnapshots.TryGetValue(key, out var existing)
                ? existing
                : new ChannelSnapshot { Key = key };

            var parameter = this.GetAdjustmentParameter(definition);
            var value = Remote.GetParameter($"{parameter}.{definition.Command}") * definition.ScaleFactor;
            var label = this.ReadChannelName(definition.IsStrip, definition.ChannelIndex + definition.Offset).ShortName;
            var muted = Remote.GetParameter($"{parameter}.Mute") > 0;

            if (snapshot.Value == value && snapshot.Label == label && snapshot.IsMuted == muted)
            {
                return false;
            }

            snapshot.Value = value;
            snapshot.Label = label;
            snapshot.IsMuted = muted;
            snapshot.IsOn = value > 0;
            snapshot.InvalidateImages();
            this._adjustmentSnapshots[key] = snapshot;

            if (notify)
            {
                this.NotifyChanged(key);
            }

            return true;
        }

        private Boolean RefreshRawCommandTarget(String key, Boolean notify = true)
        {
            if (!this._connected)
            {
                return false;
            }

            if (!this._rawCommandSnapshots.TryGetValue(key, out var snapshot))
            {
                return false;
            }

            // A plain parameter is on when it is 1; a script is on while Voicemeeter matches it (see RawScript).
            var value = RawScript.IsScript(snapshot.Api)
                ? RawScript.Evaluate(snapshot.Api, Remote.TryGetParameter) == true
                : Remote.TryGetBooleanParameter(NormalizeRawCommandTarget(snapshot.Api), out var isOn) && isOn;
            if (snapshot.IsOn == value)
            {
                return false;
            }

            snapshot.IsOn = value;
            snapshot.InvalidateImages();

            if (notify)
            {
                this.NotifyChanged(key);
            }

            return true;
        }

        private Boolean RefreshRawAdjustmentTarget(String key, Boolean notify = true)
        {
            if (!this._connected)
            {
                return false;
            }

            if (!this._rawAdjustmentSnapshots.TryGetValue(key, out var snapshot))
            {
                return false;
            }

            var value = Remote.GetParameter(snapshot.Api);
            if (snapshot.Value == value)
            {
                return false;
            }

            snapshot.Value = value;
            snapshot.InvalidateImages();

            if (notify)
            {
                this.NotifyChanged(key);
            }

            return true;
        }

        private Boolean RefreshLevelTarget(String key, Boolean notify = true)
        {
            if (!this._connected)
            {
                return false;
            }

            if (!this._levelSnapshots.TryGetValue(key, out var snapshot))
            {
                return false;
            }

            var values = new Single[snapshot.ChannelNumbers.Length];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = Remote.GetLevel(snapshot.LevelType, snapshot.ChannelNumbers[i]);
            }

            if (snapshot.Values.AsSpan().SequenceEqual(values))
            {
                return false;
            }

            snapshot.Values = values;
            snapshot.InvalidateImages();

            if (notify)
            {
                this.NotifyChanged(key);
            }

            return true;
        }

        private void NotifyChanged(String key)
        {
            Action[] callbacks;
            lock (this._gate)
            {
                callbacks = this._callbacks.TryGetValue(key, out var list) ? list.ToArray() : [];
            }

            foreach (var callback in callbacks)
            {
                callback();
            }
        }

        private void NotifyChanged(IEnumerable<String> keys)
        {
            foreach (var key in keys.Distinct(StringComparer.Ordinal))
            {
                this.NotifyChanged(key);
            }
        }

        // Every button changes look when the placeholder comes or goes, whether or not its value changed.
        private void OnOfflineChanged()
        {
            PluginLog.Info(this._offline.IsOffline ? "VM offline: showing the placeholder" : "VM offline: placeholder cleared");

            String[] keys;
            lock (this._gate)
            {
                keys = this._callbacks.Keys.ToArray();
            }

            this.NotifyChanged(keys);
            this.OfflineChanged?.Invoke();
        }

        private String GetBooleanParameter(BooleanDefinition definition) =>
            definition.IsMultiAction
                ? $"{(definition.IsStrip ? "Strip" : "Bus")}[{definition.MainIndex + definition.Offset}].{definition.Command}{definition.ActionIndex + 1}"
                : $"{(definition.IsStrip ? "Strip" : "Bus")}[{definition.ActionIndex + definition.Offset}].{definition.Command}";

        private String GetAdjustmentParameter(AdjustmentDefinition definition) =>
            $"{(definition.IsStrip ? "Strip" : "Bus")}[{definition.ChannelIndex + definition.Offset}]";

        private ChannelName ReadChannelName(Boolean isStrip, Int32 channelIndex)
        {
            if (this._refreshChannelNames != null && this._refreshChannelNames.TryGetValue((isStrip, channelIndex), out var cached))
            {
                return cached;
            }

            var label = Remote.GetTextParameter($"{(isStrip ? "Strip" : "Bus")}[{channelIndex}].Label");
            var name = ChannelName.Create(isStrip, channelIndex, label);
            this._refreshChannelNames?.Add((isStrip, channelIndex), name);
            return name;
        }

        private static String BuildLevelConfig(String name, SKColor backgroundColor, SKColor? barColor, SKColor nameColor) =>
            $"name={NormalizeKey(name)}|bg={ToKeyColor(backgroundColor)}|bar={(barColor.HasValue ? ToKeyColor(barColor.Value) : "zones")}|text={ToKeyColor(nameColor)}";

        private static String BuildRawCommandConfig(String name, SKColor onColor, SKColor offColor) =>
            $"name={NormalizeKey(name)}|on={ToKeyColor(onColor)}|off={ToKeyColor(offColor)}";

        private static String BuildRawAdjustmentConfig(String name, Single steps, Int32 minValue, Int32 maxValue, SKColor backgroundColor, SKColor foregroundColor) =>
            $"name={NormalizeKey(name)}|steps={steps.ToString(CultureInfo.InvariantCulture)}|min={minValue}|max={maxValue}|bg={ToKeyColor(backgroundColor)}|fg={ToKeyColor(foregroundColor)}";

        private static String NormalizeRawCommandTarget(String api)
        {
            if (String.IsNullOrWhiteSpace(api))
            {
                return String.Empty;
            }

            return RawScript.GetTarget(RawScript.SplitCommands(api).FirstOrDefault()) ?? String.Empty;
        }

        private static String NormalizeKey(String value) => String.IsNullOrWhiteSpace(value) ? String.Empty : value.Trim();

        private static String ToKeyColor(SKColor color) => $"#{color.Red:x2}{color.Green:x2}{color.Blue:x2}";

        private static Int32 GetDecimalPlaces(Single value)
        {
            var str = value.ToString(CultureInfo.InvariantCulture);
            var index = str.IndexOf('.');
            return index == -1 ? 0 : str.Length - index - 1;
        }

        public void Dispose()
        {
            if (this._disposed)
            {
                return;
            }

            this._disposed = true;
            this.Stop();
            this._offline.Dispose();
        }
    }
}
