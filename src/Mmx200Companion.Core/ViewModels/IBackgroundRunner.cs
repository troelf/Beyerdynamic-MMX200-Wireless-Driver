namespace Mmx200Companion.Core.ViewModels;

/// <summary>Takes work off the UI thread that may take long.</summary>
/// <remarks>
/// <para>What the view models rely on:</para>
/// <list type="bullet">
/// <item>The work is done one after the other, in the order given. What comes later may undo what
/// came before, and some of the services may only be used by one thread at a time.</item>
/// <item>An exception neither ends the app nor keeps the following work from being done.</item>
/// <item>When the app exits, work that has already been given is still done: the last change of the
/// equalizer may be among it.</item>
/// </list>
/// </remarks>
public interface IBackgroundRunner
{
    /// <summary>Does not wait for the work.</summary>
    void Run(Action work);
}
