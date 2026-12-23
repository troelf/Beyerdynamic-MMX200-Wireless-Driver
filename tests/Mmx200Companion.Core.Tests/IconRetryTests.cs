using Mmx200Companion.Core.Shell;

namespace Mmx200Companion.Core.Tests;

public class IconRetryTests
{
    [Fact]
    public void Tries_again_every_two_seconds_for_a_minute_and_then_gives_up()
    {
        var retry = new IconRetry();
        var waited = TimeSpan.Zero;
        var attempts = 1;

        while (retry.OnFailed() is { } delay)
        {
            Assert.Equal(TimeSpan.FromSeconds(2), delay);
            waited += delay;
            attempts++;
        }

        Assert.Equal(TimeSpan.FromSeconds(60), waited);
        Assert.Equal(31, attempts);
        Assert.Equal(attempts, retry.Failures);
    }

    [Fact]
    public void Does_not_start_again_after_giving_up()
    {
        var retry = new IconRetry();
        while (retry.OnFailed() is not null)
        {
        }

        Assert.Null(retry.OnFailed());
    }

    [Fact]
    public void Success_makes_the_next_failure_the_first_one_again()
    {
        var retry = new IconRetry();
        while (retry.OnFailed() is not null)
        {
        }

        retry.OnSucceeded();

        Assert.Equal(0, retry.Failures);
        Assert.Equal(IconRetry.Delay, retry.OnFailed());
        Assert.Equal(1, retry.Failures);
    }
}
