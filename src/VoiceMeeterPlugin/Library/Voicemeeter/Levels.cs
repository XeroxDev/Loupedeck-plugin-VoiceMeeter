namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    using System.Reactive.Linq;

    /// <summary>
    /// Observable levels monitor.  Use Rx to subscribe to the levels of the selected Channels.
    /// Usage:
    ///  using System.Reactive.Linq;
    ///  var levels = new Voicemeeter.Levels(channels, 20);
    ///  var subscription = levels.Subscribe(x => DoSomethingWithFloatArray(x));
    ///  ...
    ///  subscription.Dispose(); levels.Dispose();
    /// </summary>
    public class Levels : IDisposable, IObservable<Single[]>
    {
        public class Channel
        {
            public LevelType LevelType { get; set; }
            public Int32 ChannelNumber { get; set; }
        };

        private readonly List<Channel> _channels;
        private readonly Dictionary<(LevelType Type, Int32 Channel), Single> _latest = new();
        private readonly List<IObserver<Single[]>> _observers = [];
        private readonly IObservable<Int32> _timer;
        private IDisposable _timerSubscription;
        private List<Single> _oldValues;
        private Boolean _disposed;

        public Levels(Int32 milliseconds = 75)
        {
            this._channels = [];
            this._timer = Observable.Interval(TimeSpan.FromMilliseconds(milliseconds)).Select(_ => 1);
            this.Watch();
        }
        
        public void AddChannel(Channel channel)
        {
            // Called from the registering thread while the timer thread reads the list.
            lock (this._channels)
            {
                // first check if there's already a channel with the same LevelType and ChannelNumber
                if (this._channels.Any(c => c.LevelType == channel.LevelType && c.ChannelNumber == channel.ChannelNumber))
                {
                    return;
                }

                this._channels.Add(channel);
            }
        }

        public void RemoveChannel(LevelType levelType, Int32 channelNumber)
        {
            lock (this._channels)
            {
                this._channels.RemoveAll(c => c.LevelType == levelType && c.ChannelNumber == channelNumber);
                this._latest.Remove((levelType, channelNumber));
            }
        }

        /// <summary>Latest value the timer read for a channel; false until the channel's first tick.</summary>
        public Boolean TryGetLatest(LevelType levelType, Int32 channelNumber, out Single value)
        {
            lock (this._channels)
            {
                return this._latest.TryGetValue((levelType, channelNumber), out value);
            }
        }

        private void Watch() =>
            this._timerSubscription = this._timer.Subscribe(_ =>
            {
                if (this._disposed)
                {
                    return;
                }

                Channel[] channels;
                lock (this._channels)
                {
                    channels = this._channels.ToArray();
                }

                if (channels.Length == 0)
                {
                    return;
                }

                var values = new List<Single>(channels.Length);
                values.AddRange(channels.Select(channel => Remote.GetLevel(channel.LevelType, channel.ChannelNumber)));

                // Publish this tick's readings so subscribers don't have to read every channel again.
                lock (this._channels)
                {
                    for (var i = 0; i < channels.Length; i++)
                    {
                        this._latest[(channels[i].LevelType, channels[i].ChannelNumber)] = values[i];
                    }
                }
                
                // Only notify when the actual level set changed.
                if (this._oldValues != null && this._oldValues.SequenceEqual(values))
                {
                    return;
                } 
                
                this._oldValues = values;
                this.Notify(values.ToArray());
            });

        public IDisposable Subscribe(IObserver<Single[]> observer)
        {
            if (!this._observers.Contains(observer))
            {
                this._observers.Add(observer);
            }

            return new Unsubscriber(this._observers, observer);
        }

        private void Notify(Single[] values)
        {
            foreach (var observer in this._observers)
            {
                observer.OnNext(values);
            }
        }

        public void Dispose()
        {
            this._disposed = true;
            this._timerSubscription?.Dispose();
        }

        private sealed class Unsubscriber(List<IObserver<Single[]>> observers, IObserver<Single[]> observer) : IDisposable
        {
            public void Dispose()
            {
                if (observer != null && observers.Contains(observer))
                {
                    observers.Remove(observer);
                }
            }
        }
    }
}
