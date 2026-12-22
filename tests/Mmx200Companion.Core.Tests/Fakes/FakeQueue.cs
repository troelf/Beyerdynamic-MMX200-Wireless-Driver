using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests.Fakes;

/// <summary>
/// Stands for the UI thread or for the background: runs everything at once or, while holding, when
/// told to.
/// </summary>
internal sealed class FakeQueue : IUiDispatcher, IBackgroundRunner
{
    private readonly Queue<Action> _held = new();

    public bool IsHolding { get; set; }

    public int HeldCount => _held.Count;

    public void Post(Action action) => Take(action);

    public void Run(Action work) => Take(work);

    public void RunHeld()
    {
        while (_held.TryDequeue(out var action))
            action();
    }

    private void Take(Action action)
    {
        if (IsHolding)
            _held.Enqueue(action);
        else
            action();
    }
}
