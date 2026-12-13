namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using System.Reactive.Concurrency;
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    /// <summary>
    /// Collapses bursts of change notifications into at most one redraw per interval.
    /// ActionEditor actions can only redraw all of their buttons at once, so redrawing on every change would cost
    /// (number of buttons) x (number of changes) renders. Ported from upstream (XeroxDev 5.0.0).
    /// </summary>
    internal sealed class RedrawCoalescer : IDisposable
    {
        public static readonly TimeSpan DefaultInterval = TimeSpan.FromMilliseconds(75);

        private readonly Object _sync = new();
        private readonly Subject<Boolean> _requests = new();
        private readonly IDisposable _subscription;
        private Boolean _disposed;

        /// <param name="redraw">Asks the SDK to redraw the action's buttons.</param>
        /// <param name="interval">The shortest time between two redraws; <see cref="DefaultInterval"/> if null.</param>
        /// <param name="scheduler">Runs the redraws; the default thread pool scheduler if null (tests pass a virtual-time one).</param>
        public RedrawCoalescer(Action redraw, TimeSpan? interval = null, IScheduler scheduler = null) =>
            this._subscription = this._requests
                .Sample(interval ?? DefaultInterval, scheduler ?? DefaultScheduler.Instance)
                .Subscribe(_ => Redraw(redraw));

        private static void Redraw(Action redraw)
        {
            try
            {
                redraw();
            }
            catch (Exception ex)
            {
                // An exception escaping here would be unhandled on a timer thread and take down the plugin service.
                PluginLog.Warning(ex, "Redraw failed");
            }
        }

        public void Request()
        {
            lock (this._sync)
            {
                if (!this._disposed)
                {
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
}
