namespace Loupedeck.VoiceMeeterPlugin.Tests;

using System.Reactive.Concurrency;

using Helpers;

using Xunit;

public class RedrawCoalescerTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(75);

    private readonly HistoricalScheduler _scheduler = new();
    private Int32 _redraws;

    private RedrawCoalescer Create(Action redraw = null) =>
        new(redraw ?? (() => this._redraws++), Interval, this._scheduler);

    [Fact]
    public void ABurstOfRequestsWithinOneIntervalRedrawsOnce()
    {
        using var coalescer = this.Create();

        for (var i = 0; i < 20; i++)
        {
            coalescer.Request();
        }

        this._scheduler.AdvanceBy(Interval);

        Assert.Equal(1, this._redraws);
    }

    [Fact]
    public void RequestsInSeparateIntervalsEachRedraw()
    {
        using var coalescer = this.Create();

        coalescer.Request();
        this._scheduler.AdvanceBy(Interval);
        coalescer.Request();
        this._scheduler.AdvanceBy(Interval);

        Assert.Equal(2, this._redraws);
    }

    [Fact]
    public void NothingIsRedrawnWithoutARequest()
    {
        using var coalescer = this.Create();

        this._scheduler.AdvanceBy(TimeSpan.FromSeconds(10));

        Assert.Equal(0, this._redraws);
    }

    [Fact]
    public void AFailedRedrawDoesNotStopLaterRedraws()
    {
        var calls = 0;
        using var coalescer = this.Create(() =>
        {
            calls++;
            throw new InvalidOperationException("drawing failed");
        });

        coalescer.Request();
        this._scheduler.AdvanceBy(Interval);
        coalescer.Request();
        this._scheduler.AdvanceBy(Interval);

        Assert.Equal(2, calls);
    }

    [Fact]
    public void RequestsAfterDisposeAreIgnored()
    {
        using var coalescer = this.Create();
        coalescer.Request();
        coalescer.Dispose();

        coalescer.Request();
        this._scheduler.AdvanceBy(TimeSpan.FromSeconds(1));

        Assert.Equal(0, this._redraws);
    }

    [Fact]
    public void DisposingTwiceIsSafe()
    {
        using var coalescer = this.Create();

        coalescer.Dispose();
        coalescer.Dispose();
    }
}
