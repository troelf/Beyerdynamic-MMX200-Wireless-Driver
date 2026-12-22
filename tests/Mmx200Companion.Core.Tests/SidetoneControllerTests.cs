using Mmx200Companion.Core.Audio;
using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.Tests;

public class SidetoneControllerTests
{
    private readonly FakeSidetone _sidetone = new();
    private readonly SidetoneController _controller;
    private readonly List<bool> _changes = [];

    public SidetoneControllerTests()
    {
        _controller = new SidetoneController(_sidetone);
        _controller.EnabledChanged += () => _changes.Add(_controller.Enabled);
    }

    [Fact]
    public void Is_disabled_at_first()
    {
        Assert.False(_controller.Enabled);
        Assert.False(_sidetone.Running);
    }

    [Fact]
    public void Enable_starts_and_requests_notice_first_time()
    {
        Assert.True(_controller.Enable(noticeAlreadyShown: false));

        Assert.True(_controller.Enabled);
        Assert.True(_sidetone.Running);
    }

    [Fact]
    public void Enable_does_not_request_notice_again()
    {
        Assert.False(_controller.Enable(noticeAlreadyShown: true));

        Assert.True(_controller.Enabled);
        Assert.True(_sidetone.Running);
    }

    [Fact]
    public void Enable_without_success_stays_disabled_and_requests_no_notice()
    {
        _sidetone.CanStart = false;

        Assert.False(_controller.Enable(noticeAlreadyShown: false));

        Assert.False(_controller.Enabled);
        Assert.Empty(_changes);
    }

    [Fact]
    public void Disable_stops()
    {
        _controller.Enable(noticeAlreadyShown: true);

        _controller.Disable();

        Assert.False(_controller.Enabled);
        Assert.False(_sidetone.Running);
    }

    [Theory]
    [InlineData(LinkState.Disconnected)]
    [InlineData(LinkState.DongleMissing)]
    public void Link_loss_stops_and_disables(LinkState state)
    {
        _controller.Enable(noticeAlreadyShown: true);

        _controller.OnLinkState(state);

        Assert.False(_controller.Enabled);
        Assert.False(_sidetone.Running);
    }

    [Theory]
    [InlineData(LinkState.Unknown)]
    [InlineData(LinkState.Connected)]
    public void Unknown_and_Connected_keep_running(LinkState state)
    {
        _controller.Enable(noticeAlreadyShown: true);

        _controller.OnLinkState(state);

        Assert.True(_controller.Enabled);
        Assert.True(_sidetone.Running);
    }

    [Fact]
    public void Missing_endpoint_stops_and_disables()
    {
        _controller.Enable(noticeAlreadyShown: true);

        _controller.OnEndpointsChanged(bothPresent: false);

        Assert.False(_controller.Enabled);
        Assert.False(_sidetone.Running);
    }

    [Fact]
    public void Present_endpoints_keep_running()
    {
        _controller.Enable(noticeAlreadyShown: true);

        _controller.OnEndpointsChanged(bothPresent: true);

        Assert.True(_controller.Enabled);
        Assert.True(_sidetone.Running);
    }

    // After the dongle is plugged in again, only the user turns the sidetone back on.
    [Fact]
    public void Returning_endpoints_and_link_do_not_start()
    {
        _controller.Enable(noticeAlreadyShown: true);
        _controller.OnEndpointsChanged(bothPresent: false);

        _controller.OnEndpointsChanged(bothPresent: true);
        _controller.OnLinkState(LinkState.Connected);

        Assert.False(_controller.Enabled);
        Assert.False(_sidetone.Running);
    }

    [Fact]
    public void Failure_while_running_disables()
    {
        _controller.Enable(noticeAlreadyShown: true);

        _sidetone.Fail();

        Assert.False(_controller.Enabled);
        Assert.Equal([true, false], _changes);
    }

    [Fact]
    public void Can_be_enabled_again_after_failure()
    {
        _controller.Enable(noticeAlreadyShown: true);
        _sidetone.Fail();

        _controller.Enable(noticeAlreadyShown: true);

        Assert.True(_controller.Enabled);
        Assert.True(_sidetone.Running);
    }

    [Fact]
    public void EnabledChanged_is_raised_for_real_changes_only()
    {
        _controller.Disable();
        _controller.OnLinkState(LinkState.Disconnected);
        _controller.Enable(noticeAlreadyShown: false);
        _controller.Enable(noticeAlreadyShown: true);
        _controller.OnLinkState(LinkState.Disconnected);
        _controller.OnEndpointsChanged(bothPresent: false);
        _controller.Disable();

        Assert.Equal([true, false], _changes);
    }

    // As a handler does that switches to the UI thread, which may just be using the controller.
    [Fact]
    public void EnabledChanged_handler_may_wait_for_another_thread_that_uses_the_controller()
    {
        var hasFinished = false;
        _controller.EnabledChanged += () =>
        {
            if (_controller.Enabled)
                hasFinished = Task.Run(_controller.Disable).Wait(TimeSpan.FromSeconds(5));
        };

        _controller.Enable(noticeAlreadyShown: true);

        Assert.True(hasFinished);
        Assert.False(_controller.Enabled);
        Assert.False(_sidetone.Running);
    }

    private sealed class FakeSidetone : ISidetone
    {
        public bool CanStart { get; set; } = true;

        public bool Running { get; private set; }

        public float Level { get; set; }

        public event Action? Stopped;

        public void Start() => Running |= CanStart;

        public void Stop() => Running = false;

        public void Fail()
        {
            Running = false;
            Stopped?.Invoke();
        }

        public void Dispose() => Stop();
    }
}
