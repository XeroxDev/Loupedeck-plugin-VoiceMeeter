namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    using System.Diagnostics;
    using System.Reactive;
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    using Helpers;

    /// <summary>
    /// Polls <see cref="Remote.GetLevel"/> for every channel added with <see cref="AddChannel"/> and publishes the levels,
    /// in the order the channels were added, whenever any of them changes. With no channels it publishes nothing.
    /// Polling runs while at least one observer is subscribed and stops for good when this is disposed.
    /// Usage: <c>var levels = new Levels(); levels.AddChannel(...); var subscription = levels.Subscribe(values => ...);</c>,
    /// then dispose both.
    /// Logs a warning when the gap between two polls is far longer than the interval (a slow subscriber also delays the
    /// next poll, so this covers both a slow read and a slow refresh), and a heartbeat with poll statistics.
    /// </summary>
    public sealed class Levels : IObservable<Single[]>, IDisposable
    {
        public sealed class Channel
        {
            public LevelType LevelType { get; set; }
            public Int32 ChannelNumber { get; set; }
        }

        private readonly List<Channel> _channels = [];
        private readonly Object _channelLock = new();

        // AsyncSubject replays its value to late subscribers, so subscribing after Dispose() doesn't start polling.
        private readonly AsyncSubject<Unit> _stop = new();
        private readonly IObservable<Single[]> _levels;

        private static readonly TimeSpan StallThreshold = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromMinutes(5);
        private readonly RateLimitedLog _stallLog = new(TimeSpan.FromSeconds(30));

        // Poll statistics. Interval ticks never overlap, so these are only touched by one thread at a time.
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private TimeSpan _lastPollAt;
        private TimeSpan _lastHeartbeatAt;
        private Int32 _polls;
        private Int32 _stalls;
        private TimeSpan _maxGap;
        private TimeSpan _maxReadDuration;

        public Levels(Int32 milliseconds = 75) =>
            this._levels = Observable.Interval(TimeSpan.FromMilliseconds(milliseconds))
                .TakeUntil(this._stop)
                .Select(_ => this.Poll())
                .Where(values => values.Length > 0)
                .DistinctUntilChanged(LevelsComparer.Instance)
                .Publish()
                .RefCount();

        public void AddChannel(Channel channel)
        {
            lock (this._channelLock)
            {
                if (this._channels.Any(c => c.LevelType == channel.LevelType && c.ChannelNumber == channel.ChannelNumber))
                {
                    return;
                }

                this._channels.Add(channel);
            }
        }

        public IDisposable Subscribe(IObserver<Single[]> observer) => this._levels.Subscribe(observer);

        public void Dispose()
        {
            this._stop.OnNext(Unit.Default);
            this._stop.OnCompleted();
        }

        private Single[] Poll()
        {
            var startedAt = this._clock.Elapsed;
            if (this._lastPollAt != TimeSpan.Zero)
            {
                var gap = startedAt - this._lastPollAt;
                if (gap > this._maxGap)
                {
                    this._maxGap = gap;
                }

                if (gap >= StallThreshold)
                {
                    this._stalls++;
                    this._stallLog.Warning($"VM levels: polling stalled for {gap.TotalMilliseconds:0} ms");
                }
            }

            var values = this.ReadLevels();

            var readDuration = this._clock.Elapsed - startedAt;
            if (readDuration > this._maxReadDuration)
            {
                this._maxReadDuration = readDuration;
            }

            this._lastPollAt = startedAt;
            this._polls++;

            if (startedAt - this._lastHeartbeatAt >= HeartbeatInterval)
            {
                PluginLog.Info($"VM levels: heartbeat polls={this._polls} channels={values.Length} stalls={this._stalls} maxGap={this._maxGap.TotalMilliseconds:0}ms maxRead={this._maxReadDuration.TotalMilliseconds:0.0}ms");
                this._lastHeartbeatAt = startedAt;
                this._polls = 0;
                this._stalls = 0;
                this._maxGap = TimeSpan.Zero;
                this._maxReadDuration = TimeSpan.Zero;
            }

            return values;
        }

        private Single[] ReadLevels()
        {
            lock (this._channelLock)
            {
                return this._channels.Select(channel => Remote.GetLevel(channel.LevelType, channel.ChannelNumber)).ToArray();
            }
        }

        private sealed class LevelsComparer : IEqualityComparer<Single[]>
        {
            public static readonly LevelsComparer Instance = new();

            public Boolean Equals(Single[] x, Single[] y) => x.AsSpan().SequenceEqual(y);

            public Int32 GetHashCode(Single[] values)
            {
                var hash = new HashCode();
                foreach (var value in values)
                {
                    hash.Add(value);
                }

                return hash.ToHashCode();
            }
        }
    }
}
