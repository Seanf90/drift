namespace Drift;

public enum CancelReason
{
    /// <summary>The user pressed Cancel.</summary>
    User,

    /// <summary>The PC slept or hibernated while the timer was running.</summary>
    SystemSuspended,
}

/// <summary>
/// The countdown state machine. It owns no timer: the UI calls <see cref="Tick"/>
/// regularly, which keeps this class free of threading and easy to test.
/// </summary>
public sealed class Countdown
{
    /// <summary>
    /// If ticks stop arriving for longer than this, the PC must have been asleep
    /// (the UI ticks every fraction of a second while awake).
    /// </summary>
    internal static readonly TimeSpan SuspendGap = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _time;
    private long _startTimestamp;
    private TimeSpan _duration;
    private DateTimeOffset _lastTickUtc;

    public Countdown(TimeProvider time) => _time = time;

    public bool IsRunning { get; private set; }

    public PowerAction Action { get; private set; }

    /// <summary>Time left, or zero when not running.</summary>
    public TimeSpan Remaining
    {
        get
        {
            if (!IsRunning) return TimeSpan.Zero;
            var left = _duration - _time.GetElapsedTime(_startTimestamp);
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>Raised once when the countdown reaches zero. The countdown is idle again by then.</summary>
    public event EventHandler<PowerAction>? Fired;

    /// <summary>Raised when a running countdown is cancelled.</summary>
    public event EventHandler<CancelReason>? Cancelled;

    public void Start(PowerAction action, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Duration must be positive.");

        Action = action;
        _duration = duration;
        _startTimestamp = _time.GetTimestamp();
        _lastTickUtc = _time.GetUtcNow();
        IsRunning = true;
    }

    public void Cancel() => Cancel(CancelReason.User);

    /// <summary>Call when Windows reports it is suspending or has resumed.</summary>
    public void OnSystemSuspendOrResume() => Cancel(CancelReason.SystemSuspended);

    /// <summary>Advance the countdown. Fires the action when time is up.</summary>
    public void Tick()
    {
        if (!IsRunning) return;

        // Safety net in case the suspend/resume notification was missed: a big jump in
        // wall-clock time between ticks means the PC was asleep. Never fire straight after
        // waking up, or the PC would shut down seconds after you turn it on in the morning.
        var now = _time.GetUtcNow();
        if (now - _lastTickUtc > SuspendGap)
        {
            Cancel(CancelReason.SystemSuspended);
            return;
        }
        _lastTickUtc = now;

        if (Remaining > TimeSpan.Zero) return;

        IsRunning = false;
        Fired?.Invoke(this, Action);
    }

    private void Cancel(CancelReason reason)
    {
        if (!IsRunning) return;
        IsRunning = false;
        Cancelled?.Invoke(this, reason);
    }
}
