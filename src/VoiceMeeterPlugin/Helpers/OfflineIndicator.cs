namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    /// <summary>
    /// Decides when buttons show the "VM offline" placeholder: only once Voicemeeter has been unreachable for a
    /// short delay, counted from a disconnect or from plugin start. The plugin reconnects within a second or two
    /// after Voicemeeter restarts its audio engine, so short drops keep the last known state on the buttons instead
    /// of flashing the placeholder. Upstream (XeroxDev 5.0.0) shows it as soon as the connection drops.
    /// </summary>
    internal sealed class OfflineIndicator : IDisposable
    {
        public static readonly TimeSpan DefaultDelay = TimeSpan.FromSeconds(3);

        private readonly Object _sync = new();
        private readonly Action _onChanged;
        private readonly TimeSpan _delay;
        private readonly ITimer _timer;
        private Boolean _connected;
        private Boolean _pending;
        private Boolean _offline;
        private Boolean _disposed;

        /// <summary>Starts the delay at once: the plugin is not connected yet when it is created.</summary>
        /// <param name="onChanged">Called, outside any lock, whenever <see cref="IsOffline"/> changes.</param>
        /// <param name="delay">How long Voicemeeter must be unreachable; <see cref="DefaultDelay"/> if null.</param>
        /// <param name="timeProvider">The clock; the system clock if null.</param>
        public OfflineIndicator(Action onChanged, TimeSpan? delay = null, TimeProvider timeProvider = null)
        {
            this._onChanged = onChanged;
            this._delay = delay ?? DefaultDelay;
            this._timer = (timeProvider ?? TimeProvider.System).CreateTimer(_ => this.OnDelayElapsed(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

            // Not connected yet at start: the delay runs until the first connection.
            this._pending = true;
            this._timer.Change(this._delay, Timeout.InfiniteTimeSpan);
        }

        public Boolean IsOffline
        {
            get
            {
                lock (this._sync)
                {
                    return this._offline;
                }
            }
        }

        public void Connected()
        {
            Boolean changed;
            lock (this._sync)
            {
                if (this._disposed)
                {
                    return;
                }

                this._connected = true;
                this._pending = false;
                this._timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                changed = this._offline;
                this._offline = false;
            }

            if (changed)
            {
                this.NotifyChanged();
            }
        }

        public void Disconnected()
        {
            lock (this._sync)
            {
                // Already waiting or already offline: a repeated disconnect must not postpone the placeholder.
                if (this._disposed || !this._connected)
                {
                    return;
                }

                this._connected = false;
                this._pending = true;
                this._timer.Change(this._delay, Timeout.InfiniteTimeSpan);
            }
        }

        private void OnDelayElapsed()
        {
            lock (this._sync)
            {
                if (this._disposed || !this._pending)
                {
                    return;
                }

                this._pending = false;
                this._offline = true;
            }

            this.NotifyChanged();
        }

        private void NotifyChanged()
        {
            try
            {
                this._onChanged();
            }
            catch (Exception ex)
            {
                // Runs on a timer thread: an exception escaping here would take down the plugin service.
                PluginLog.Warning(ex, "Offline indicator change handler failed");
            }
        }

        public void Dispose()
        {
            lock (this._sync)
            {
                if (this._disposed)
                {
                    return;
                }

                this._disposed = true;
                this._pending = false;
            }

            this._timer.Dispose();
        }
    }
}
