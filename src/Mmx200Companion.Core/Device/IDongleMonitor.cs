namespace Mmx200Companion.Core.Device;

/// <summary>
/// Watches for the dongle and reads its input reports; it never writes to the device.
/// Events may be raised on a background thread.
/// </summary>
public interface IDongleMonitor : IDisposable
{
    bool IsPresent { get; }

    event Action<bool>? PresenceChanged;

    event Action<HidReport>? ReportReceived;

    void Start();
}
