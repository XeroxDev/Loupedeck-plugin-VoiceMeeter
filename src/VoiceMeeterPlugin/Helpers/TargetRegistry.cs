namespace Loupedeck.VoiceMeeterPlugin.Helpers;

/// <summary>
/// Tracks the state-manager targets an ActionEditor action has registered, one per distinct button
/// configuration, and releases the ones no button has asked for recently.
/// The Loupedeck editor renders a button for every keystroke in its fields and every step of a slider,
/// and each of those configurations becomes its own target; without this they would all stay registered
/// (and keep being polled) until the plugin service restarts.
/// After releasing targets it asks for a redraw, so buttons that are still visible render again and
/// re-register themselves right away.
/// </summary>
internal sealed class TargetRegistry<TTag> : IDisposable where TTag : class
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30);

    private sealed class Entry
    {
        public IDisposable Subscription { get; set; }
        public DateTime LastSeenUtc { get; set; }
        public TTag Tag { get; set; }
    }

    private readonly Object _sync = new();
    private readonly Dictionary<String, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Action<String> _unregister;
    private readonly Action _redrawAll;
    private readonly Timer _sweepTimer;
    private Boolean _disposed;

    /// <param name="unregister">Removes a target from the state manager.</param>
    /// <param name="redrawAll">Asks the SDK to redraw all of the action's buttons.</param>
    public TargetRegistry(Action<String> unregister, Action redrawAll)
    {
        this._unregister = unregister;
        this._redrawAll = redrawAll;
        this._sweepTimer = new Timer(_ => this.Sweep(), null, IdleTimeout, IdleTimeout);
    }

    /// <summary>
    /// Marks the target as in use. Returns true if it is new: the caller must then register it with the
    /// state manager and hand the subscription to <see cref="SetSubscription"/>.
    /// </summary>
    public Boolean Touch(String key, TTag tag = null)
    {
        lock (this._sync)
        {
            if (this._disposed)
            {
                return false;
            }

            if (this._entries.TryGetValue(key, out var entry))
            {
                entry.LastSeenUtc = DateTime.UtcNow;
                if (tag != null)
                {
                    entry.Tag = tag;
                }

                return false;
            }

            this._entries[key] = new Entry { LastSeenUtc = DateTime.UtcNow, Tag = tag };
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

                var cutoff = DateTime.UtcNow - IdleTimeout;
                stale = this._entries.Where(e => e.Value.LastSeenUtc < cutoff).ToList();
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

            // Buttons that are still visible render again and re-register.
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
