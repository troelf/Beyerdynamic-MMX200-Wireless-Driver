namespace Mmx200Companion.Core.ViewModels;

/// <summary>Gives access to the UI thread.</summary>
public interface IUiDispatcher
{
    /// <summary>
    /// Has the action run on the UI thread, after those posted before. May be called from any
    /// thread and does not wait for the action.
    /// </summary>
    void Post(Action action);
}
