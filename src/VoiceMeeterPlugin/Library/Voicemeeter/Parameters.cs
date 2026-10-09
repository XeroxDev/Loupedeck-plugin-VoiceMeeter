namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    using System.Reactive;
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    /// <summary>
    /// Polls <see cref="Remote.IsParametersDirty"/> and publishes every non-zero result (&gt; 0 changed, &lt; 0 error).
    /// Polling runs while at least one observer is subscribed and stops for good when this is disposed.
    /// Usage: <c>var parameters = new Parameters(); var subscription = parameters.Subscribe(result => ...);</c>,
    /// then dispose both.
    /// </summary>
    public sealed class Parameters : IObservable<Int32>, IDisposable
    {
        // AsyncSubject replays its value to late subscribers, so subscribing after Dispose() doesn't start polling.
        private readonly AsyncSubject<Unit> _stop = new();
        private readonly IObservable<Int32> _results;

        public Parameters(Int32 milliseconds = 50) =>
            this._results = Observable.Interval(TimeSpan.FromMilliseconds(milliseconds))
                .TakeUntil(this._stop)
                .Select(_ => Remote.IsParametersDirty())
                .Where(result => result != 0)
                .Publish()
                .RefCount();

        public IDisposable Subscribe(IObserver<Int32> observer) => this._results.Subscribe(observer);

        public void Dispose()
        {
            this._stop.OnNext(Unit.Default);
            this._stop.OnCompleted();
        }
    }
}
