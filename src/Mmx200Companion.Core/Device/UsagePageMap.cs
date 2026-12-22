namespace Mmx200Companion.Core.Device;

/// <summary>Translates between the channels of the dongle and their HID usage pages.</summary>
public static class UsagePageMap
{
    /// <summary>Returns null for a usage page that is none of the dongle's known channels.</summary>
    public static HidChannel? FromUsagePage(ushort page)
    {
        foreach (var channel in Enum.GetValues<HidChannel>())
        {
            if (ToUsagePage(channel) == page)
                return channel;
        }

        return null;
    }

    /// <summary>The usage page that identifies a channel.</summary>
    public static ushort ToUsagePage(HidChannel channel) => channel switch
    {
        HidChannel.VendorCommand => 0xFF99,
        HidChannel.VendorStatus => 0xFF90,
        HidChannel.Consumer => 0x000C,
        HidChannel.Telephony => 0x000B,
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
    };
}
