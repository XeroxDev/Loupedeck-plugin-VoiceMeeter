namespace Loupedeck.VoiceMeeterPlugin.Helpers;

/// <summary>
/// Bookkeeping for the built-in actions, which offer one parameter per strip/bus (210 in total on Potato) while
/// only a handful sit on the device. A parameter's target is registered with the state manager (and so re-read
/// on every Voicemeeter change) only once the SDK uses it: an image, a name, a press or a turn.
/// <para>
/// Parameters are created only after Voicemeeter connected for the first time. Requests that arrive before
/// that are remembered and caught up in <see cref="MarkReady"/>, so buttons shown at startup switch from the
/// offline placeholder to their real image.
/// </para>
/// <para>
/// Registered targets are never released while the plugin runs: there is no visibility signal from the SDK,
/// and a released target would stop updating a button that is still shown.
/// </para>
/// </summary>
internal sealed class OnDemandTargets
{
    private readonly Object _gate = new();
    private readonly HashSet<String> _registered = new(StringComparer.Ordinal);
    private readonly HashSet<String> _pending = new(StringComparer.Ordinal);
    private readonly Dictionary<String, IDisposable> _subscriptions = new(StringComparer.Ordinal);
    private readonly Func<String, Boolean> _register;
    private readonly Func<String, IDisposable> _subscribe;
    private readonly Action<String> _redraw;
    private Boolean _ready;
    private Boolean _loaded;

    /// <summary>Wires the targets to the state manager and the SDK; nothing is registered until it is used.</summary>
    /// <param name="register">Registers the parameter's target; false if the parameter is unknown.</param>
    /// <param name="subscribe">Subscribes to the parameter's changes (invokes the callback right away).</param>
    /// <param name="redraw">Asks the SDK to redraw one parameter.</param>
    public OnDemandTargets(Func<String, Boolean> register, Func<String, IDisposable> subscribe, Action<String> redraw)
    {
        this._register = register;
        this._subscribe = subscribe;
        this._redraw = redraw;
    }

    /// <summary>
    /// Call from every SDK entry point before touching the parameter's state.
    /// Returns false while the parameter doesn't exist yet (before the first connect) or is unknown.
    /// </summary>
    public Boolean Use(String actionParameter)
    {
        if (String.IsNullOrEmpty(actionParameter))
        {
            return false;
        }

        lock (this._gate)
        {
            if (this._registered.Contains(actionParameter))
            {
                return true;
            }

            if (!this._ready)
            {
                this._pending.Add(actionParameter);
                return false;
            }
        }

        // Registering reads Voicemeeter and may notify: never under the gate.
        if (!this._register(actionParameter))
        {
            return false;
        }

        Boolean first;
        lock (this._gate)
        {
            first = this._registered.Add(actionParameter);
        }

        if (first)
        {
            PluginLog.Verbose($"VM targets: registered '{actionParameter}' on first use");
            this.SubscribeIfLoaded(actionParameter);
        }

        return true;
    }

    /// <summary>All parameters exist now: register the ones requested before, and redraw them.</summary>
    public void MarkReady()
    {
        String[] pending;
        lock (this._gate)
        {
            this._ready = true;
            pending = this._pending.ToArray();
            this._pending.Clear();
        }

        foreach (var actionParameter in pending)
        {
            if (this.Use(actionParameter))
            {
                this._redraw(actionParameter);
            }
        }
    }

    public void Load()
    {
        String[] registered;
        lock (this._gate)
        {
            this._loaded = true;
            registered = this._registered.ToArray();
        }

        foreach (var actionParameter in registered)
        {
            this.SubscribeIfLoaded(actionParameter);
        }
    }

    public void Unload()
    {
        IDisposable[] subscriptions;
        lock (this._gate)
        {
            this._loaded = false;
            subscriptions = this._subscriptions.Values.ToArray();
            this._subscriptions.Clear();
        }

        foreach (var subscription in subscriptions)
        {
            subscription?.Dispose();
        }
    }

    // The gate only guards the bookkeeping: subscribing runs the callback right away, which calls into the SDK.
    private void SubscribeIfLoaded(String actionParameter)
    {
        lock (this._gate)
        {
            if (!this._loaded || this._subscriptions.ContainsKey(actionParameter))
            {
                return;
            }

            // Reserve the slot so a concurrent call doesn't subscribe twice.
            this._subscriptions[actionParameter] = null;
        }

        var subscription = this._subscribe(actionParameter);
        lock (this._gate)
        {
            if (this._loaded && this._subscriptions.TryGetValue(actionParameter, out var reserved) && reserved == null)
            {
                this._subscriptions[actionParameter] = subscription;
                return;
            }
        }

        // Unloaded meanwhile.
        subscription?.Dispose();
    }
}
