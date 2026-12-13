namespace Loupedeck.VoiceMeeterPlugin.Tests;

/// <summary>
/// A clock the test moves by hand. Timers it creates never fire on their own: <see cref="Advance"/> moves the
/// clock and then runs every timer callback once, as a timer due in that time would.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly List<TimerCallback> _callbacks = [];
    private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => this._now;

    public override ITimer CreateTimer(TimerCallback callback, Object state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, () => callback(state));
        this._callbacks.Add(timer.Fire);
        return timer;
    }

    public void Advance(TimeSpan by)
    {
        this._now += by;
        foreach (var callback in this._callbacks.ToList())
        {
            callback(null);
        }
    }

    private sealed class ManualTimer(ManualTimeProvider owner, Action fire) : ITimer
    {
        private Boolean _disposed;

        public void Fire(Object _)
        {
            if (!this._disposed)
            {
                fire();
            }
        }

        public Boolean Change(TimeSpan dueTime, TimeSpan period) => !this._disposed;

        public void Dispose()
        {
            this._disposed = true;
            owner._callbacks.Remove(this.Fire);
        }

        public ValueTask DisposeAsync()
        {
            this.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
