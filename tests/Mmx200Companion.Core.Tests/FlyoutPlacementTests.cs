using Mmx200Companion.Core.Shell;

namespace Mmx200Companion.Core.Tests;

public class FlyoutPlacementTests
{
    private const int Width = 360, Height = 400, Margin = 12;

    // A second monitor to the left of the main one, so that coordinates are negative.
    private static readonly PixelRect Screen = new(-1920, -100, 0, 980);

    [Theory]
    [InlineData(TaskbarEdge.Bottom, -372, 520)]
    [InlineData(TaskbarEdge.Top, -372, -40)]
    [InlineData(TaskbarEdge.Left, -1860, 568)]
    [InlineData(TaskbarEdge.Right, -420, 568)]
    public void Is_next_to_the_notification_area(TaskbarEdge edge, int x, int y)
    {
        var workArea = edge switch
        {
            TaskbarEdge.Bottom => Screen with { Bottom = Screen.Bottom - 48 },
            TaskbarEdge.Top => Screen with { Top = Screen.Top + 48 },
            TaskbarEdge.Left => Screen with { Left = Screen.Left + 48 },
            _ => Screen with { Right = Screen.Right - 48 },
        };

        Assert.Equal((x, y), Place(workArea, Taskbar(edge), edge));
    }

    [Theory]
    [InlineData(TaskbarEdge.Bottom)]
    [InlineData(TaskbarEdge.Top)]
    [InlineData(TaskbarEdge.Left)]
    [InlineData(TaskbarEdge.Right)]
    public void Does_not_cover_a_taskbar_that_hides_itself(TaskbarEdge edge)
    {
        // Such a taskbar does not make the work area smaller.
        var (x, y) = Place(Screen, Taskbar(edge), edge);

        var taskbar = Taskbar(edge);
        var isApart = x >= taskbar.Right || x + Width <= taskbar.Left
            || y >= taskbar.Bottom || y + Height <= taskbar.Top;
        Assert.True(isApart);
    }

    [Fact]
    public void Top_left_corner_stays_visible_when_there_is_not_enough_room()
    {
        var tiny = new PixelRect(0, 0, 300, 200);

        Assert.Equal((0, 0), Place(tiny, new PixelRect(0, 200, 300, 240), TaskbarEdge.Bottom));
    }

    private static (int X, int Y) Place(PixelRect workArea, PixelRect taskbar, TaskbarEdge edge) =>
        FlyoutPlacement.Place(workArea, taskbar, edge, Width, Height, Margin);

    private static PixelRect Taskbar(TaskbarEdge edge) => edge switch
    {
        TaskbarEdge.Bottom => Screen with { Top = Screen.Bottom - 48 },
        TaskbarEdge.Top => Screen with { Bottom = Screen.Top + 48 },
        TaskbarEdge.Left => Screen with { Right = Screen.Left + 48 },
        _ => Screen with { Left = Screen.Right - 48 },
    };
}
