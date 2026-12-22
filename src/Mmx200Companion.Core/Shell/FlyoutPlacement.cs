namespace Mmx200Companion.Core.Shell;

/// <summary>A rectangle in physical pixels. The right and bottom edges are not part of it.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom);

/// <summary>The edge of the screen the taskbar is at, with the values that Windows uses.</summary>
public enum TaskbarEdge
{
    Left = 0,
    Top = 1,
    Right = 2,
    Bottom = 3,
}

/// <summary>Finds the place for the small window that opens from the notification area.</summary>
public static class FlyoutPlacement
{
    /// <summary>
    /// The top left corner of a window next to the end of the taskbar where the notification area is.
    /// If there is not enough room, it is the right or bottom part of the window that is cut off.
    /// </summary>
    /// <param name="workArea">The work area of the monitor with the taskbar.</param>
    /// <param name="taskbar">
    /// Where the taskbar is. It overlaps the work area if it hides itself while it is not used.
    /// </param>
    /// <param name="edge">The edge of the screen the taskbar is at.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="height">The height of the window.</param>
    /// <param name="margin">The distance to the taskbar and to the edge of the screen.</param>
    public static (int X, int Y) Place(
        PixelRect workArea, PixelRect taskbar, TaskbarEdge edge, int width, int height, int margin)
    {
        var free = edge switch
        {
            TaskbarEdge.Left => workArea with { Left = Math.Max(workArea.Left, taskbar.Right) },
            TaskbarEdge.Top => workArea with { Top = Math.Max(workArea.Top, taskbar.Bottom) },
            TaskbarEdge.Right => workArea with { Right = Math.Min(workArea.Right, taskbar.Left) },
            _ => workArea with { Bottom = Math.Min(workArea.Bottom, taskbar.Top) },
        };

        // The notification area is at the right end of the taskbar, or at the lower one.
        var x = edge == TaskbarEdge.Left ? free.Left + margin : free.Right - margin - width;
        var y = edge == TaskbarEdge.Top ? free.Top + margin : free.Bottom - margin - height;
        return (Math.Max(x, free.Left), Math.Max(y, free.Top));
    }
}
