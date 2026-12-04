namespace Loupedeck.VoiceMeeterPlugin.Helpers;

using System.Reactive.Linq;
using System.Reactive.Subjects;

/// <summary>
/// Collapses bursts of change notifications into at most one redraw per interval.
/// ActionEditor actions can only refresh all of their buttons at once, so redrawing on every
/// change would cost (number of buttons) x (number of changes) renders.
/// </summary>
internal sealed class RedrawCoalescer : IDisposable
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMilliseconds(75);

    private readonly Object _sync = new();
    private readonly Subject<Boolean> _requests = new();
    private readonly IDisposable _subscription;
    private Boolean _disposed;

    public RedrawCoalescer(Action redraw, TimeSpan? interval = null) =>
        this._subscription = this._requests
            .Sample(interval ?? DefaultInterval)
            .Subscribe(_ =>
            {
                try
                {
                    PerfCounters.Redraw();
                    redraw();
                }
                catch (Exception ex)
                {
                    // An exception escaping here would be unhandled on a timer thread and take down the plugin service.
                    PluginLog.Warning(ex, "Redraw failed");
                }
            });

    public void Request()
    {
        lock (this._sync)
        {
            if (!this._disposed)
            {
                PerfCounters.RedrawRequest();
                this._requests.OnNext(true);
            }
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
        }

        this._subscription.Dispose();
        this._requests.Dispose();
    }
}
