namespace Loupedeck.VoiceMeeterPlugin.Tests;

/// <summary>
/// A clock the test moves by hand. Timers it creates only fire inside <see cref="Advance"/>, once for each time
/// they fall due in the span it moves over.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => this._now;

    public override ITimer CreateTimer(TimerCallback callback, Object state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, () => callback(state));
        timer.Change(dueTime, period);
        this._timers.Add(timer);
        return timer;
    }

    public void Advance(TimeSpan by)
    {
        var end = this._now + by;
        while (true)
        {
            var next = this._timers
                .Where(t => t.Due is { } due && due <= end)
                .OrderBy(t => t.Due)
                .FirstOrDefault();
            if (next?.Due is not { } nextDue)
            {
                break;
            }

            this._now = nextDue;
            next.Fire();
        }

        this._now = end;
    }

    private sealed class ManualTimer(ManualTimeProvider owner, Action callback) : ITimer
    {
        private TimeSpan _period;

        public DateTimeOffset? Due { get; private set; }

        public void Fire()
        {
            this.Due = this._period > TimeSpan.Zero && this._period != Timeout.InfiniteTimeSpan ? this.Due + this._period : null;
            callback();
        }

        public Boolean Change(TimeSpan dueTime, TimeSpan period)
        {
            this._period = period;
            this.Due = dueTime == Timeout.InfiniteTimeSpan ? null : owner._now + dueTime;
            return true;
        }

        public void Dispose()
        {
            this.Due = null;
            owner._timers.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            this.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
