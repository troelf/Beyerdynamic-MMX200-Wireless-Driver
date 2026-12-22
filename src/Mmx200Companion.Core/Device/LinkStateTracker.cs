namespace Mmx200Companion.Core.Device;

/// <summary>
/// Derives the link state from the presence of the dongle and its status reports.
/// Not thread-safe: the caller has to serialize the calls.
/// </summary>
public sealed class LinkStateTracker
{
    private const byte StatusReportId = 0x55;
    private const byte ConnectedStatus = 0x00;
    private const byte DisconnectedStatus = 0x01;

    private readonly bool _trustStatusReport;

    /// <param name="trustStatusReport">
    /// If false, reports are never evaluated and the state only follows the dongle.
    /// </param>
    public LinkStateTracker(bool trustStatusReport) => _trustStatusReport = trustStatusReport;

    public LinkState State { get; private set; } = LinkState.DongleMissing;

    /// <summary>Raised with the new state, and only when the state really changes.</summary>
    public event Action<LinkState>? Changed;

    public void OnPresenceChanged(bool present)
    {
        if (!present)
            SetState(LinkState.DongleMissing);
        else if (State == LinkState.DongleMissing)
            SetState(LinkState.Unknown);
    }

    public void OnReport(HidReport report)
    {
        if (!_trustStatusReport || State == LinkState.DongleMissing)
            return;

        // Byte 2 of the status report carries the link state; shorter reports do not match.
        if (report is not { Channel: HidChannel.VendorStatus, Data: [StatusReportId, _, var status, ..] })
            return;

        if (status == ConnectedStatus)
            SetState(LinkState.Connected);
        else if (status == DisconnectedStatus)
            SetState(LinkState.Disconnected);
    }

    private void SetState(LinkState state)
    {
        if (state == State)
            return;

        State = state;
        Changed?.Invoke(state);
    }
}
