namespace Mmx200Companion.Core.ViewModels;

/// <summary>
/// Runs an action once a series of quick changes, such as those of a slider being dragged, has
/// ended. To be used on the UI thread, which is also where the action runs.
/// </summary>
internal sealed class Debouncer : IDisposable
{
    /// <summary>For how long there must be no change.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(150);

    private readonly Action _action;
    private readonly ITimer _timer;
    private bool _isPending;

    public Debouncer(Action action, IUiDispatcher ui, TimeProvider time)
    {
        _action = action;
        _timer = time.CreateTimer(
            _ => ui.Post(RunIfPending), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>To be called after every change.</summary>
    public void Restart()
    {
        _isPending = true;
        _timer.Change(Delay, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Runs the action at once if it is still to be run.</summary>
    public void Dispose()
    {
        _timer.Dispose();
        RunIfPending();
    }

    private void RunIfPending()
    {
        if (!_isPending)
            return;

        _isPending = false;
        _action();
    }
}
