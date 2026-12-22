using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests;

public class BackgroundRunnerTests
{
    // Only reached when a test fails.
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    [Fact]
    public void Work_is_done_in_order_on_one_thread_of_its_own()
    {
        var runner = new BackgroundRunner();
        var order = new List<int>();
        var threads = new HashSet<int>();

        for (var i = 0; i < 500; i++)
        {
            var number = i;
            runner.Run(() =>
            {
                order.Add(number);
                threads.Add(Environment.CurrentManagedThreadId);
            });
        }

        Assert.True(runner.Stop(Long));
        Assert.Equal(Enumerable.Range(0, 500), order);
        Assert.NotEqual(Environment.CurrentManagedThreadId, Assert.Single(threads));
    }

    [Fact]
    public void Run_does_not_wait_for_the_work()
    {
        var runner = new BackgroundRunner();
        using var mayFinish = new ManualResetEventSlim();
        var hasFinished = false;

        runner.Run(() => hasFinished = mayFinish.Wait(Long));

        Assert.False(hasFinished);
        mayFinish.Set();
        Assert.True(runner.Stop(Long));
        Assert.True(hasFinished);
    }

    [Fact]
    public void Exception_is_logged_and_the_following_work_is_done()
    {
        var log = new List<string>();
        var runner = new BackgroundRunner(log.Add);
        var isDone = false;

        runner.Run(() => throw new InvalidOperationException("the reason"));
        runner.Run(() => isDone = true);

        Assert.True(runner.Stop(Long));
        Assert.True(isDone);
        Assert.Contains("the reason", Assert.Single(log));
    }

    [Fact]
    public void Stop_does_not_wait_longer_than_allowed()
    {
        var runner = new BackgroundRunner();
        using var mayFinish = new ManualResetEventSlim();
        runner.Run(() => mayFinish.Wait(Long));

        Assert.False(runner.Stop(TimeSpan.FromMilliseconds(20)));

        mayFinish.Set();
        Assert.True(runner.Stop(Long));
    }

    [Fact]
    public void Work_given_after_the_end_is_dropped()
    {
        var runner = new BackgroundRunner();
        runner.Stop(Long);
        var isDone = false;

        runner.Run(() => isDone = true);

        Assert.True(runner.Stop(Long));
        Assert.False(isDone);
    }
}
