using System.Collections.Concurrent;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>Does all work one after the other on a single thread of its own.</summary>
public sealed class BackgroundRunner : IBackgroundRunner
{
    private readonly Action<string>? _log;
    private readonly BlockingCollection<Action> _work = [];
    private readonly Thread _thread;
    private readonly Lock _lock = new();

    /// <param name="log">Receives a message for every work that failed. It must not throw.</param>
    public BackgroundRunner(Action<string>? log = null)
    {
        _log = log;
        _thread = new Thread(DoWork) { IsBackground = true, Name = "Background work" };
        _thread.Start();
    }

    /// <inheritdoc/>
    /// <remarks>May be called from any thread. Has no effect after <see cref="Stop"/>.</remarks>
    public void Run(Action work)
    {
        lock (_lock)
        {
            if (!_work.IsAddingCompleted)
                _work.Add(work);
        }
    }

    /// <summary>
    /// Accepts no more work and waits until what has been given is done. May be called repeatedly, but
    /// not from within the work.
    /// </summary>
    /// <returns>
    /// False if that took longer than allowed. The work then goes on, at most until the app exits.
    /// </returns>
    public bool Stop(TimeSpan timeout)
    {
        lock (_lock)
            _work.CompleteAdding();

        return _thread.Join(timeout);
    }

    private void DoWork()
    {
        foreach (var work in _work.GetConsumingEnumerable())
        {
            try
            {
                work();
            }
            catch (Exception e)
            {
                // Unhandled, it would end the whole app.
                _log?.Invoke($"background work failed: {e}");
            }
        }
    }
}
