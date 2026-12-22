namespace Mmx200Companion.Core.ViewModels;

/// <summary>
/// Decides whether a list that grows at its end keeps showing the newest row: until the user scrolls
/// up, and again once the end is back in view.
/// </summary>
public sealed class FollowTail
{
    /// <summary>Whether the list is to stay at its end when it grows.</summary>
    public bool IsFollowing { get; private set; } = true;

    /// <summary>
    /// To be called whenever the position, the length or the room of the list has changed, but not for
    /// a jump to the end that was asked for here. All numbers count rows.
    /// </summary>
    /// <param name="extentChange">By how much the list has become longer.</param>
    /// <param name="verticalChange">By how much the list has moved down.</param>
    /// <param name="offset">The first row that is visible.</param>
    /// <param name="viewport">
    /// How many rows are visible. If they differ in height, this changes by scrolling alone and so says
    /// nothing about who has moved the list.
    /// </param>
    /// <param name="extent">The length of the list.</param>
    /// <returns>Whether the list has to jump to its end now.</returns>
    public bool OnScrolled(
        double extentChange, double verticalChange, double offset, double viewport, double extent)
    {
        var rowsBelow = extent - viewport - offset;
        var isAtEnd = rowsBelow < 1;

        // If only the position has changed, it was the user. The row before the last is where a step up
        // leads to, but also where WPF may stop on the way down if the rows differ in height.
        if (extentChange == 0 && verticalChange != 0)
            IsFollowing = isAtEnd || (verticalChange > 0 && rowsBelow <= 1);
        else if (isAtEnd)
            IsFollowing = true;

        return IsFollowing && rowsBelow > 0;
    }

    /// <summary>To be called when the list goes back to its end after something else has moved it.</summary>
    public void Resume() => IsFollowing = true;
}
