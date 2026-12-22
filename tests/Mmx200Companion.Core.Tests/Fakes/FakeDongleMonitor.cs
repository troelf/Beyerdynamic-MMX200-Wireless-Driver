using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.Tests.Fakes;

internal sealed class FakeDongleMonitor : IDongleMonitor
{
    public bool IsPresent { get; set; }

    public bool IsStarted { get; private set; }

    public event Action<bool>? PresenceChanged;

    public event Action<HidReport>? ReportReceived;

    /// <summary>What is subscribed now; null for nothing.</summary>
    public Action<bool>? PresenceSubscribers => PresenceChanged;

    /// <summary>What is subscribed now; null for nothing.</summary>
    public Action<HidReport>? ReportSubscribers => ReportReceived;

    public void Start() => IsStarted = true;

    public void Plug()
    {
        IsPresent = true;
        PresenceChanged?.Invoke(true);
    }

    public void Unplug()
    {
        IsPresent = false;
        PresenceChanged?.Invoke(false);
    }

    /// <summary>A status report as the dongle is said to send it.</summary>
    public void ReportLink(bool connected) => ReportReceived?.Invoke(LinkReport(connected));

    public static HidReport LinkReport(bool connected) =>
        new(DateTimeOffset.UnixEpoch, HidChannel.VendorStatus, [0x55, 0, (byte)(connected ? 0 : 1)]);

    public void Dispose()
    {
    }
}
