namespace Loupedeck.VoiceMeeterPlugin.Tests;

using Helpers;

using Xunit;

public class OfflineIndicatorTests
{
    private static readonly TimeSpan Delay = OfflineIndicator.DefaultDelay;
    private static readonly TimeSpan JustUnderDelay = Delay - TimeSpan.FromMilliseconds(100);

    private readonly ManualTimeProvider _time = new();
    private Int32 _changes;

    private OfflineIndicator Create(Action onChanged = null) =>
        new(onChanged ?? (() => this._changes++), Delay, this._time);

    [Fact]
    public void ItIsNotOfflineAtFirst()
    {
        using var offline = this.Create();

        Assert.False(offline.IsOffline);
    }

    [Fact]
    public void NoConnectionWithinTheDelayAfterStartingShowsOffline()
    {
        using var offline = this.Create();

        this._time.Advance(Delay);

        Assert.True(offline.IsOffline);
        Assert.Equal(1, this._changes);
    }

    [Fact]
    public void ConnectingWithinTheDelayAfterStartingNeverShowsOffline()
    {
        using var offline = this.Create();

        this._time.Advance(JustUnderDelay);
        offline.Connected();
        this._time.Advance(TimeSpan.FromMinutes(1));

        Assert.False(offline.IsOffline);
        Assert.Equal(0, this._changes);
    }

    [Fact]
    public void ADisconnectShowsOfflineOnlyOnceTheDelayHasPassed()
    {
        using var offline = this.Create();
        offline.Connected();

        offline.Disconnected();
        this._time.Advance(JustUnderDelay);
        Assert.False(offline.IsOffline);

        this._time.Advance(TimeSpan.FromMilliseconds(100));
        Assert.True(offline.IsOffline);
        Assert.Equal(1, this._changes);
    }

    [Fact]
    public void AShortDisconnectNeverShowsOffline()
    {
        using var offline = this.Create();
        offline.Connected();

        offline.Disconnected();
        this._time.Advance(JustUnderDelay);
        offline.Connected();
        this._time.Advance(TimeSpan.FromMinutes(1));

        Assert.False(offline.IsOffline);
        Assert.Equal(0, this._changes);
    }

    [Fact]
    public void ReconnectingClearsOfflineAtOnce()
    {
        using var offline = this.Create();
        this._time.Advance(Delay);

        offline.Connected();

        Assert.False(offline.IsOffline);
        Assert.Equal(2, this._changes);
    }

    [Fact]
    public void RepeatedDisconnectsDoNotPostponeOffline()
    {
        using var offline = this.Create();
        offline.Connected();

        offline.Disconnected();
        this._time.Advance(TimeSpan.FromSeconds(1));
        offline.Disconnected();
        this._time.Advance(Delay - TimeSpan.FromSeconds(1));

        Assert.True(offline.IsOffline);
        Assert.Equal(1, this._changes);
    }

    [Fact]
    public void RepeatedConnectsChangeNothing()
    {
        using var offline = this.Create();

        offline.Connected();
        offline.Connected();

        Assert.False(offline.IsOffline);
        Assert.Equal(0, this._changes);
    }

    [Fact]
    public void NothingChangesAfterDispose()
    {
        var offline = this.Create();

        offline.Dispose();
        this._time.Advance(TimeSpan.FromMinutes(1));

        Assert.False(offline.IsOffline);
        Assert.Equal(0, this._changes);
    }

    [Fact]
    public void AFailingChangeHandlerDoesNotEscapeTheTimer()
    {
        using var offline = this.Create(() => throw new InvalidOperationException("redraw failed"));

        var ex = Record.Exception(() => this._time.Advance(Delay));

        Assert.Null(ex);
        Assert.True(offline.IsOffline);
    }
}
