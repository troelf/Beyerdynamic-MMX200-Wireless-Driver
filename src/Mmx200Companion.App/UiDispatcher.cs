using System.Windows.Threading;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>The UI thread of WPF. Drops what is posted once it is shutting down.</summary>
internal sealed class UiDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public void Post(Action action)
    {
        // Should the shutdown start right after this check, WPF drops the action by itself.
        if (!dispatcher.HasShutdownStarted)
            dispatcher.BeginInvoke(action);
    }
}
