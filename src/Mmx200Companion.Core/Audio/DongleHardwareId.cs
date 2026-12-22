namespace Mmx200Companion.Core.Audio;

/// <summary>Recognizes the dongle by the USB ids in the hardware id of an audio endpoint.</summary>
public static class DongleHardwareId
{
    private const string UsbIds = "VID_2E50&PID_002F";

    /// <summary>
    /// Whether the value belongs to the dongle, as
    /// <c>{1}.USB\VID_2E50&amp;PID_002F&amp;MI_01\7&amp;…</c> does. Null stands for an endpoint
    /// that has no hardware id.
    /// </summary>
    public static bool IsIn(string? value) =>
        value is not null && value.Contains(UsbIds, StringComparison.OrdinalIgnoreCase);
}
