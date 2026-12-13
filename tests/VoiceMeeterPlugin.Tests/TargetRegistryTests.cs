namespace Loupedeck.VoiceMeeterPlugin.Tests;

using Helpers;

using Xunit;

public class TargetRegistryTests
{
    private static readonly TimeSpan JustUnderIdle = TimeSpan.FromSeconds(29);

    // The sweep runs every IdleTimeout, so an idle target is released within two of them.
    private static readonly TimeSpan ReleaseWindow = TargetRegistry<String>.IdleTimeout * 2;

    private readonly ManualTimeProvider _time = new();
    private readonly List<String> _unregistered = [];
    private Int32 _redraws;

    private TargetRegistry<String> Create(Action<String> unregister = null) =>
        new(unregister ?? this._unregistered.Add, () => this._redraws++, this._time);

    private sealed class FakeSubscription : IDisposable
    {
        public Boolean Disposed { get; private set; }

        public void Dispose() => this.Disposed = true;
    }

    [Fact]
    public void OnlyTheFirstTouchOfAKeyAsksForRegistration()
    {
        using var targets = this.Create();

        Assert.True(targets.Touch("a"));
        Assert.False(targets.Touch("a"));
        Assert.True(targets.Touch("b"));
    }

    [Fact]
    public void ATargetIdleForTheTimeoutIsReleased()
    {
        using var targets = this.Create();
        var subscription = new FakeSubscription();
        targets.Touch("a");
        targets.SetSubscription("a", subscription);

        this._time.Advance(ReleaseWindow);

        Assert.True(subscription.Disposed);
        Assert.Equal(["a"], this._unregistered);
        Assert.Equal(1, this._redraws);
    }

    [Fact]
    public void ATargetTouchedWithinTheTimeoutIsKept()
    {
        using var targets = this.Create();
        targets.Touch("a");

        this._time.Advance(JustUnderIdle);
        targets.Touch("a");
        this._time.Advance(JustUnderIdle);

        Assert.Empty(this._unregistered);
        Assert.Equal(0, this._redraws);
    }

    [Fact]
    public void OnlyIdleTargetsAreReleased()
    {
        using var targets = this.Create();
        targets.Touch("idle");
        this._time.Advance(TimeSpan.FromSeconds(45));
        targets.Touch("busy");

        // The sweep at 60 s: "idle" was last drawn 60 s ago, "busy" 15 s ago.
        this._time.Advance(TimeSpan.FromSeconds(15));

        Assert.Equal(["idle"], this._unregistered);
    }

    [Fact]
    public void AReleasedTargetAsksForRegistrationAgain()
    {
        using var targets = this.Create();
        targets.Touch("a");
        this._time.Advance(ReleaseWindow);

        Assert.True(targets.Touch("a"));
    }

    [Fact]
    public void TheTagIsTheOneFromTheLatestTouch()
    {
        using var targets = this.Create();
        targets.Touch("a", "first");
        targets.Touch("a", "second");
        targets.Touch("a");

        Assert.Equal("second", targets.GetTag("a"));
        Assert.Null(targets.GetTag("unknown"));
    }

    [Fact]
    public void ASubscriptionForATargetReleasedMeanwhileIsDisposed()
    {
        using var targets = this.Create();
        targets.Touch("a");
        this._time.Advance(ReleaseWindow);
        var late = new FakeSubscription();

        targets.SetSubscription("a", late);

        Assert.True(late.Disposed);
    }

    [Fact]
    public void DisposeReleasesEveryTargetAndStopsRegistration()
    {
        var targets = this.Create();
        var subscription = new FakeSubscription();
        targets.Touch("a");
        targets.SetSubscription("a", subscription);
        targets.Touch("b");

        targets.Dispose();

        Assert.True(subscription.Disposed);
        Assert.Equal(["a", "b"], this._unregistered.Order());
        Assert.False(targets.Touch("c"));
    }

    [Fact]
    public void AFailingUnregisterDoesNotEscapeTheSweep()
    {
        using var targets = this.Create(_ => throw new InvalidOperationException("state manager failed"));
        targets.Touch("a");

        var ex = Record.Exception(() => this._time.Advance(ReleaseWindow));

        Assert.Null(ex);
    }
}
