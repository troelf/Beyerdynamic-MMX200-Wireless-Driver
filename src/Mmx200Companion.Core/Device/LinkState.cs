namespace Mmx200Companion.Core.Device;

/// <summary>What is known about the dongle and the headset's radio link to it.</summary>
public enum LinkState
{
    DongleMissing,

    /// <summary>The dongle is present, but no status report has been evaluated yet.</summary>
    Unknown,

    Connected,
    Disconnected,
}
