using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.Tests;

public class LinkStateTrackerTests
{
    [Fact]
    public void Starts_DongleMissing()
    {
        var tracker = new LinkStateTracker(trustStatusReport: true);

        Assert.Equal(LinkState.DongleMissing, tracker.State);
    }

    [Fact]
    public void Presence_true_gives_Unknown()
    {
        var tracker = new LinkStateTracker(trustStatusReport: true);

        tracker.OnPresenceChanged(true);

        Assert.Equal(LinkState.Unknown, tracker.State);
    }

    [Fact]
    public void Repeated_presence_true_keeps_state()
    {
        var tracker = ConnectedTracker();
        var changes = RecordChanges(tracker);

        tracker.OnPresenceChanged(true);

        Assert.Equal(LinkState.Connected, tracker.State);
        Assert.Empty(changes);
    }

    [Fact]
    public void Presence_false_gives_DongleMissing_from_any_state()
    {
        foreach (var tracker in new[] { PresentTracker(), ConnectedTracker(), DisconnectedTracker() })
        {
            tracker.OnPresenceChanged(false);

            Assert.Equal(LinkState.DongleMissing, tracker.State);
        }
    }

    [Fact]
    public void Replug_resets_Connected_to_Unknown()
    {
        var tracker = ConnectedTracker();
        Assert.Equal(LinkState.Connected, tracker.State);

        tracker.OnPresenceChanged(false);
        tracker.OnPresenceChanged(true);

        Assert.Equal(LinkState.Unknown, tracker.State);
    }

    [Fact]
    public void Report_55_xx_00_gives_Connected()
    {
        var tracker = PresentTracker();

        tracker.OnReport(Report([0x55, 0x6B, 0x00]));

        Assert.Equal(LinkState.Connected, tracker.State);
    }

    [Fact]
    public void Report_55_xx_01_gives_Disconnected()
    {
        var tracker = PresentTracker();

        tracker.OnReport(Report([0x55, 0x6B, 0x01]));

        Assert.Equal(LinkState.Disconnected, tracker.State);
    }

    [Fact]
    public void Full_length_report_is_evaluated()
    {
        // The dongle's input reports on this channel are 64 bytes long.
        var data = new byte[64];
        data[0] = 0x55;
        data[2] = 0x01;
        var tracker = PresentTracker();

        tracker.OnReport(Report(data));

        Assert.Equal(LinkState.Disconnected, tracker.State);
    }

    [Theory]
    [InlineData(HidChannel.VendorStatus, new byte[] { 0x55, 0x6B })]
    [InlineData(HidChannel.VendorStatus, new byte[] { 0x55, 0x6B, 0x02 })]
    [InlineData(HidChannel.VendorStatus, new byte[] { 0x54, 0x00, 0x00 })]
    [InlineData(HidChannel.VendorCommand, new byte[] { 0x55, 0x00, 0x00 })]
    [InlineData(HidChannel.VendorStatus, new byte[0])]
    public void Ignored_reports_keep_state(HidChannel channel, byte[] data)
    {
        // Every state with a dongle present, so that neither a wrong reading of the report
        // nor a reset to Unknown goes unnoticed.
        foreach (var tracker in new[] { PresentTracker(), ConnectedTracker(), DisconnectedTracker() })
        {
            var before = tracker.State;
            var changes = RecordChanges(tracker);

            tracker.OnReport(Report(data, channel));

            Assert.Equal(before, tracker.State);
            Assert.Empty(changes);
        }
    }

    [Fact]
    public void Untrusted_tracker_ignores_status_reports()
    {
        var tracker = PresentTracker(trustStatusReport: false);

        tracker.OnReport(Report([0x55, 0x6B, 0x00]));
        Assert.Equal(LinkState.Unknown, tracker.State);

        tracker.OnReport(Report([0x55, 0x6B, 0x01]));
        Assert.Equal(LinkState.Unknown, tracker.State);
    }

    [Fact]
    public void Report_while_DongleMissing_is_ignored()
    {
        var tracker = new LinkStateTracker(trustStatusReport: true);
        var changes = RecordChanges(tracker);

        tracker.OnReport(Report([0x55, 0x6B, 0x00]));

        Assert.Equal(LinkState.DongleMissing, tracker.State);
        Assert.Empty(changes);
    }

    [Fact]
    public void Changed_fires_once_per_change()
    {
        var tracker = new LinkStateTracker(trustStatusReport: true);
        var changes = RecordChanges(tracker);

        tracker.OnPresenceChanged(true);
        tracker.OnReport(Report([0x55, 0x6B, 0x00]));
        tracker.OnReport(Report([0x55, 0x6B, 0x00]));
        tracker.OnPresenceChanged(false);
        tracker.OnPresenceChanged(false);

        Assert.Equal([LinkState.Unknown, LinkState.Connected, LinkState.DongleMissing], changes);
    }

    private static HidReport Report(byte[] data, HidChannel channel = HidChannel.VendorStatus) =>
        new(DateTimeOffset.UnixEpoch, channel, data);

    private static LinkStateTracker PresentTracker(bool trustStatusReport = true)
    {
        var tracker = new LinkStateTracker(trustStatusReport);
        tracker.OnPresenceChanged(true);
        return tracker;
    }

    private static LinkStateTracker ConnectedTracker()
    {
        var tracker = PresentTracker();
        tracker.OnReport(Report([0x55, 0x6B, 0x00]));
        return tracker;
    }

    private static LinkStateTracker DisconnectedTracker()
    {
        var tracker = PresentTracker();
        tracker.OnReport(Report([0x55, 0x6B, 0x01]));
        return tracker;
    }

    private static List<LinkState> RecordChanges(LinkStateTracker tracker)
    {
        var changes = new List<LinkState>();
        tracker.Changed += changes.Add;
        return changes;
    }
}
