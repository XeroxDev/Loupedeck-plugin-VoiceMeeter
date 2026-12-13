namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    /// <summary>
    /// Tracks the state-manager targets an ActionEditor action has registered, one per distinct button
    /// configuration, and releases the ones no button has asked for recently.
    /// The Loupedeck editor renders a button for every keystroke in its fields and every step of a slider, and each
    /// of those configurations becomes its own target; without this they would all stay registered (and keep being
    /// polled) until the plugin service restarts.
    /// After releasing targets it asks for a redraw, so buttons that are still visible render again and register
    /// themselves again straight away. Ported from upstream (XeroxDev 5.0.0), with the clock injected for tests.
    /// </summary>
    internal sealed class TargetRegistry<TTag> : IDisposable where TTag : class
    {
        public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30);

        private sealed class Entry
        {
            public IDisposable Subscription { get; set; }
            public DateTimeOffset LastSeen { get; set; }
            public TTag Tag { get; set; }
        }

        private readonly Object _sync = new();
        private readonly Dictionary<String, Entry> _entries = new(StringComparer.Ordinal);
        private readonly Action<String> _unregister;
        private readonly Action _redrawAll;
        private readonly TimeProvider _time;
        private readonly ITimer _sweepTimer;
        private Boolean _disposed;

        /// <summary>Starts the sweep timer that releases targets no button has drawn for <see cref="IdleTimeout"/>.</summary>
        /// <param name="unregister">Removes a target from the state manager.</param>
        /// <param name="redrawAll">Asks the SDK to redraw all of the action's buttons.</param>
        /// <param name="timeProvider">The clock and sweep timer; the system clock if null.</param>
        public TargetRegistry(Action<String> unregister, Action redrawAll, TimeProvider timeProvider = null)
        {
            this._unregister = unregister;
            this._redrawAll = redrawAll;
            this._time = timeProvider ?? TimeProvider.System;
            this._sweepTimer = this._time.CreateTimer(_ => this.Sweep(), null, IdleTimeout, IdleTimeout);
        }

        /// <summary>
        /// Marks the target as in use. Returns true if it is new: the caller must then register it with the state
        /// manager and hand the subscription to <see cref="SetSubscription"/>.
        /// </summary>
        public Boolean Touch(String key, TTag tag = null)
        {
            lock (this._sync)
            {
                if (this._disposed)
                {
                    return false;
                }

                var now = this._time.GetUtcNow();
                if (this._entries.TryGetValue(key, out var entry))
                {
                    entry.LastSeen = now;
                    if (tag != null)
                    {
                        entry.Tag = tag;
                    }

                    return false;
                }

                this._entries[key] = new Entry { LastSeen = now, Tag = tag };
                return true;
            }
        }

        public void SetSubscription(String key, IDisposable subscription)
        {
            lock (this._sync)
            {
                if (!this._disposed && this._entries.TryGetValue(key, out var entry) && entry.Subscription == null)
                {
                    entry.Subscription = subscription;
                    return;
                }
            }

            // Released or unloaded in the meantime.
            subscription?.Dispose();
        }

        public TTag GetTag(String key)
        {
            lock (this._sync)
            {
                return this._entries.TryGetValue(key, out var entry) ? entry.Tag : null;
            }
        }

        private void Sweep()
        {
            try
            {
                List<KeyValuePair<String, Entry>> stale;
                lock (this._sync)
                {
                    if (this._disposed)
                    {
                        return;
                    }

                    var cutoff = this._time.GetUtcNow() - IdleTimeout;
                    stale = this._entries.Where(e => e.Value.LastSeen < cutoff).ToList();
                    foreach (var item in stale)
                    {
                        this._entries.Remove(item.Key);
                    }
                }

                if (stale.Count == 0)
                {
                    return;
                }

                foreach (var item in stale)
                {
                    item.Value.Subscription?.Dispose();
                    this._unregister(item.Key);
                }

                PluginLog.Verbose($"Released {stale.Count} unused target(s)");

                // Buttons that are still visible render again and register again.
                this._redrawAll();
            }
            catch (Exception ex)
            {
                // Never let this escape on a timer thread: it would take down the plugin service.
                PluginLog.Warning(ex, "Target sweep failed");
            }
        }

        public void Dispose()
        {
            List<KeyValuePair<String, Entry>> entries;
            lock (this._sync)
            {
                if (this._disposed)
                {
                    return;
                }

                this._disposed = true;
                entries = this._entries.ToList();
                this._entries.Clear();
            }

            this._sweepTimer.Dispose();
            foreach (var item in entries)
            {
                item.Value.Subscription?.Dispose();
                this._unregister(item.Key);
            }
        }
    }
}
