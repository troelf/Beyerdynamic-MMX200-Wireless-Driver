namespace Mmx200Companion.Core.Tests.Fakes;

/// <summary>A clock that only moves when told to, in a time zone one hour ahead of UTC.</summary>
internal sealed class FakeTime : TimeProvider
{
    private readonly List<Timer> _timers = [];
    private DateTimeOffset _now = new(2026, 12, 22, 19, 15, 0, TimeSpan.Zero);

    public override TimeZoneInfo LocalTimeZone { get; } =
        TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(1), null, null);

    public override DateTimeOffset GetUtcNow() => _now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Timer(this, () => callback(state));
        timer.Change(dueTime, period);
        _timers.Add(timer);
        return timer;
    }

    /// <summary>Moves the clock and runs the timers that are due by then.</summary>
    public void Advance(int milliseconds)
    {
        _now += TimeSpan.FromMilliseconds(milliseconds);
        foreach (var timer in _timers.ToArray())
            timer.RunIfDue();
    }

    // Runs once per Change(), which is all that is needed here.
    private sealed class Timer(FakeTime time, Action callback) : ITimer
    {
        private DateTimeOffset? _due;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            _due = dueTime == Timeout.InfiniteTimeSpan ? null : time._now + dueTime;
            return true;
        }

        public void RunIfDue()
        {
            if (_due > time._now || _due is null)
                return;

            _due = null;
            callback();
        }

        public void Dispose() => _due = null;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
