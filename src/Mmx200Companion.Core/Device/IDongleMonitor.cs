namespace Mmx200Companion.Core.Device;

/// <summary>
/// Watches for the dongle and reads its input reports; it never writes to the device.
/// </summary>
/// <remarks>
/// <para>What subscribers can rely on:</para>
/// <list type="bullet">
/// <item>All events are raised on a background thread, one after the other. A handler that
/// takes long holds up the following ones.</item>
/// <item><see cref="PresenceChanged"/> is raised with true before the first
/// <see cref="ReportReceived"/> of each time the dongle is plugged in.</item>
/// <item>Every removal raises <see cref="PresenceChanged"/> with false. Replugging raises
/// false and then true, however quickly it is done.</item>
/// </list>
/// <para>
/// <see cref="IDisposable.Dispose"/> ends the monitoring. It may be called from an event handler
/// and more than once. It does not wait for the background thread, so an event that is just being
/// raised can still arrive; no others follow.
/// </para>
/// </remarks>
public interface IDongleMonitor : IDisposable
{
    bool IsPresent { get; }

    /// <summary>Raised with true when the dongle appears and with false when it is gone.</summary>
    event Action<bool>? PresenceChanged;

    event Action<HidReport>? ReportReceived;

    /// <summary>
    /// Starts monitoring and returns at once. If the dongle is already plugged in,
    /// <see cref="PresenceChanged"/> is raised with true.
    /// </summary>
    void Start();
}
