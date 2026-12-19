namespace Drift.Tests;

public class CountdownTests
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(250);

    private readonly ManualTimeProvider _time = new();
    private readonly Countdown _countdown;
    private readonly List<PowerAction> _fired = [];
    private readonly List<CancelReason> _cancelled = [];

    public CountdownTests()
    {
        _countdown = new Countdown(_time);
        _countdown.Fired += (_, action) => _fired.Add(action);
        _countdown.Cancelled += (_, reason) => _cancelled.Add(reason);
    }

    /// <summary>Simulates the UI ticking normally while the PC is awake.</summary>
    private void RunFor(TimeSpan duration)
    {
        for (var elapsed = TimeSpan.Zero; elapsed < duration; elapsed += TickInterval)
        {
            _time.Advance(TickInterval);
            _countdown.Tick();
        }
    }

    [Fact]
    public void Is_idle_before_starting()
    {
        Assert.False(_countdown.IsRunning);
        Assert.Equal(TimeSpan.Zero, _countdown.Remaining);
    }

    [Fact]
    public void Counts_down_without_firing_early()
    {
        _countdown.Start(PowerAction.Sleep, TimeSpan.FromMinutes(30));

        RunFor(TimeSpan.FromMinutes(10));

        Assert.True(_countdown.IsRunning);
        Assert.Equal(TimeSpan.FromMinutes(20), _countdown.Remaining);
        Assert.Empty(_fired);
    }

    [Fact]
    public void Fires_once_when_time_is_up_and_becomes_idle()
    {
        _countdown.Start(PowerAction.Hibernate, TimeSpan.FromMinutes(15));

        RunFor(TimeSpan.FromMinutes(15));
        RunFor(TimeSpan.FromMinutes(1));

        Assert.Equal([PowerAction.Hibernate], _fired);
        Assert.False(_countdown.IsRunning);
        Assert.Equal(TimeSpan.Zero, _countdown.Remaining);
        Assert.Empty(_cancelled);
    }

    [Fact]
    public void Can_start_again_after_firing()
    {
        _countdown.Start(PowerAction.Sleep, TimeSpan.FromMinutes(1));
        RunFor(TimeSpan.FromMinutes(1));

        _countdown.Start(PowerAction.Shutdown, TimeSpan.FromMinutes(2));
        RunFor(TimeSpan.FromMinutes(2));

        Assert.Equal([PowerAction.Sleep, PowerAction.Shutdown], _fired);
    }

    [Fact]
    public void User_cancel_stops_the_countdown()
    {
        _countdown.Start(PowerAction.Shutdown, TimeSpan.FromMinutes(5));
        RunFor(TimeSpan.FromMinutes(1));

        _countdown.Cancel();
        RunFor(TimeSpan.FromMinutes(10));

        Assert.Equal([CancelReason.User], _cancelled);
        Assert.Empty(_fired);
        Assert.False(_countdown.IsRunning);
    }

    [Fact]
    public void Cancel_when_idle_does_nothing()
    {
        _countdown.Cancel();
        _countdown.OnSystemSuspendOrResume();

        Assert.Empty(_cancelled);
    }

    [Fact]
    public void Suspend_or_resume_notification_cancels_a_running_countdown()
    {
        _countdown.Start(PowerAction.Shutdown, TimeSpan.FromMinutes(90));
        RunFor(TimeSpan.FromMinutes(30));

        _countdown.OnSystemSuspendOrResume();

        Assert.Equal([CancelReason.SystemSuspended], _cancelled);
        Assert.False(_countdown.IsRunning);
    }

    [Fact]
    public void Waking_up_after_the_deadline_cancels_instead_of_firing()
    {
        // Windows' own sleep kicks in 30 minutes into a 90-minute shutdown timer, and the
        // power notification is missed. Next morning the first tick must not shut down.
        _countdown.Start(PowerAction.Shutdown, TimeSpan.FromMinutes(90));
        RunFor(TimeSpan.FromMinutes(30));

        _time.Advance(TimeSpan.FromHours(8)); // asleep: no ticks
        _countdown.Tick();

        Assert.Empty(_fired);
        Assert.Equal([CancelReason.SystemSuspended], _cancelled);
    }

    [Fact]
    public void A_short_hiccup_between_ticks_is_not_treated_as_sleep()
    {
        _countdown.Start(PowerAction.Sleep, TimeSpan.FromMinutes(5));

        _time.Advance(TimeSpan.FromSeconds(10)); // e.g. a busy UI thread
        _countdown.Tick();

        Assert.True(_countdown.IsRunning);
        Assert.Empty(_cancelled);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_non_positive_durations(int minutes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _countdown.Start(PowerAction.Sleep, TimeSpan.FromMinutes(minutes)));
    }
}
