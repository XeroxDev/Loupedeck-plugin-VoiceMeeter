namespace Loupedeck.VoiceMeeterPlugin.Helpers;

/// <summary>
/// Cheap counters for the plugin's hot paths, logged (verbose) every 30 seconds while anything happened.
/// Use them to see whether time goes into native calls, change notifications or rendering.
/// </summary>
internal static class PerfCounters
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private static readonly Object Sync = new();

    private static Int64 _nativeCalls;
    private static Int64 _notifications;
    private static Int64 _redrawRequests;
    private static Int64 _redraws;
    private static Int64 _renders;
    private static Int64 _cacheHits;
    private static Timer _timer;

    /// <summary>A call into the Voicemeeter Remote DLL.</summary>
    public static void NativeCall() => Interlocked.Increment(ref _nativeCalls);

    /// <summary>A state-change callback delivered to an action.</summary>
    public static void Notification() => Interlocked.Increment(ref _notifications);

    /// <summary>An action asked for a redraw (before coalescing).</summary>
    public static void RedrawRequest() => Interlocked.Increment(ref _redrawRequests);

    /// <summary>A coalesced redraw actually sent to the SDK.</summary>
    public static void Redraw() => Interlocked.Increment(ref _redraws);

    /// <summary>An image actually drawn.</summary>
    public static void Render() => Interlocked.Increment(ref _renders);

    /// <summary>An image served from the cache instead of being drawn.</summary>
    public static void CacheHit() => Interlocked.Increment(ref _cacheHits);

    /// <summary>Optional extra state appended to each log line (e.g. how many targets are active).</summary>
    public static Func<String> Describe { get; set; }

    public static void Start()
    {
        lock (Sync)
        {
            _timer ??= new Timer(_ => Flush(), null, Interval, Interval);
        }
    }

    public static void Stop()
    {
        lock (Sync)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    private static void Flush()
    {
        try
        {
            var native = Interlocked.Exchange(ref _nativeCalls, 0);
            var notifications = Interlocked.Exchange(ref _notifications, 0);
            var redrawRequests = Interlocked.Exchange(ref _redrawRequests, 0);
            var redraws = Interlocked.Exchange(ref _redraws, 0);
            var renders = Interlocked.Exchange(ref _renders, 0);
            var cacheHits = Interlocked.Exchange(ref _cacheHits, 0);

            if (native + notifications + redrawRequests + redraws + renders + cacheHits == 0)
            {
                return;
            }

            String extra = null;
            try
            {
                extra = Describe?.Invoke();
            }
            catch
            {
                // diagnostics only
            }

            var seconds = Interval.TotalSeconds;
            PluginLog.Verbose(
                $"Perf per {seconds:0}s: native={native} ({native / seconds:0.#}/s), " +
                $"notifications={notifications}, redrawRequests={redrawRequests}, redraws={redraws}, " +
                $"renders={renders} ({renders / seconds:0.#}/s), cacheHits={cacheHits}" +
                (String.IsNullOrEmpty(extra) ? String.Empty : $", {extra}"));
        }
        catch
        {
            // Never let diagnostics take down the plugin service from a timer thread.
        }
    }
}
