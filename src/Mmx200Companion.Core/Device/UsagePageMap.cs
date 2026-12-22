namespace Mmx200Companion.Core.Device;

/// <summary>Tells which channel of the dongle a HID usage page stands for.</summary>
public static class UsagePageMap
{
    /// <summary>Returns null for a usage page that is none of the dongle's known channels.</summary>
    public static HidChannel? FromUsagePage(ushort page) => page switch
    {
        0xFF99 => HidChannel.VendorCommand,
        0xFF90 => HidChannel.VendorStatus,
        0x000C => HidChannel.Consumer,
        0x000B => HidChannel.Telephony,
        _ => null,
    };
}
