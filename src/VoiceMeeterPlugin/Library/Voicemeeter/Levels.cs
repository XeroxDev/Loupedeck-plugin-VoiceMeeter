namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    using System.Reactive;
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    /// <summary>
    /// Polls <see cref="Remote.GetLevel"/> for every channel added with <see cref="AddChannel"/> and publishes the levels,
    /// in the order the channels were added, whenever any of them changes. With no channels it publishes nothing.
    /// Polling runs while at least one observer is subscribed and stops for good when this is disposed.
    /// Usage: <c>var levels = new Levels(); levels.AddChannel(...); var subscription = levels.Subscribe(values => ...);</c>,
    /// then dispose both.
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

        public Levels(Int32 milliseconds = 75) =>
            this._levels = Observable.Interval(TimeSpan.FromMilliseconds(milliseconds))
                .TakeUntil(this._stop)
                .Select(_ => this.ReadLevels())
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
