using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests;

// The numbers count rows, as the list does. How many of them fit in changes while scrolling, because
// a long report takes more lines than a short one.
public class FollowTailTests
{
    private readonly FollowTail _tail = new();

    [Fact]
    public void Follows_new_rows_from_the_start()
    {
        Assert.True(_tail.IsFollowing);
        Assert.True(_tail.OnScrolled(extentChange: 1, verticalChange: 0, offset: 133, viewport: 17, extent: 151));
        Assert.True(_tail.IsFollowing);
    }

    [Fact]
    public void Scrolling_up_stops_following_even_if_more_rows_fit_in_there()
    {
        // From 133 of 133 with 17 rows to 130 of 131 with 19 rows.
        var hasToJump = _tail.OnScrolled(extentChange: 0, verticalChange: -3, offset: 130, viewport: 19, extent: 150);

        Assert.False(hasToJump);
        Assert.False(_tail.IsFollowing);
    }

    [Fact]
    public void A_single_row_up_is_enough_to_stop_following()
    {
        var hasToJump = _tail.OnScrolled(extentChange: 0, verticalChange: -1, offset: 132, viewport: 17, extent: 150);

        Assert.False(hasToJump);
        Assert.False(_tail.IsFollowing);
    }

    [Fact]
    public void New_rows_leave_the_position_alone_while_not_following()
    {
        ScrollUp();

        Assert.False(_tail.OnScrolled(extentChange: 1, verticalChange: 0, offset: 130, viewport: 19, extent: 151));
        Assert.False(_tail.OnScrolled(extentChange: 20, verticalChange: 0, offset: 130, viewport: 19, extent: 171));
        Assert.False(_tail.IsFollowing);
    }

    [Fact]
    public void Scrolling_down_but_not_to_the_end_does_not_follow()
    {
        ScrollUp();

        Assert.False(_tail.OnScrolled(extentChange: 0, verticalChange: 1, offset: 131, viewport: 17, extent: 150));
        Assert.False(_tail.IsFollowing);
    }

    [Theory]
    [InlineData(3, 133, 17)]
    [InlineData(5, 135, 15)]
    public void Follows_again_once_back_at_the_end(double verticalChange, double offset, double viewport)
    {
        ScrollUp();

        Assert.False(_tail.OnScrolled(extentChange: 0, verticalChange, offset, viewport, extent: 150));
        Assert.True(_tail.IsFollowing);
        Assert.True(_tail.OnScrolled(extentChange: 1, verticalChange: 0, offset, viewport, extent: 151));
    }

    [Fact]
    public void Follows_again_and_goes_the_rest_of_the_way_if_the_user_ends_up_one_row_short()
    {
        ScrollUp();

        // WPF does that to the End key if the rows differ in height.
        Assert.True(_tail.OnScrolled(extentChange: 0, verticalChange: 2, offset: 132, viewport: 17, extent: 150));
        Assert.True(_tail.IsFollowing);
    }

    [Fact]
    public void Stays_at_the_end_when_only_the_room_changes()
    {
        Assert.True(_tail.OnScrolled(extentChange: 0, verticalChange: 0, offset: 133, viewport: 9, extent: 150));
        Assert.True(_tail.IsFollowing);
    }

    [Fact]
    public void A_change_of_the_room_leaves_the_position_alone_while_not_following()
    {
        ScrollUp();

        Assert.False(_tail.OnScrolled(extentChange: 0, verticalChange: 0, offset: 130, viewport: 9, extent: 150));
        Assert.False(_tail.IsFollowing);
    }

    [Fact]
    public void Follows_again_once_there_is_room_for_everything_down_to_the_end()
    {
        ScrollUp();

        Assert.False(_tail.OnScrolled(extentChange: 0, verticalChange: 0, offset: 130, viewport: 20, extent: 150));
        Assert.True(_tail.IsFollowing);
    }

    [Fact]
    public void Follows_again_after_the_list_was_cleared()
    {
        ScrollUp();

        _tail.OnScrolled(extentChange: -150, verticalChange: -130, offset: 0, viewport: 0, extent: 0);

        Assert.True(_tail.IsFollowing);
        Assert.True(_tail.OnScrolled(extentChange: 80, verticalChange: 0, offset: 0, viewport: 17, extent: 80));
    }

    [Fact]
    public void Can_be_made_to_follow_again_after_something_else_has_moved_the_list()
    {
        ScrollUp();

        _tail.Resume();

        Assert.True(_tail.IsFollowing);
    }

    private void ScrollUp() =>
        _tail.OnScrolled(extentChange: 0, verticalChange: -3, offset: 130, viewport: 19, extent: 150);
}
