namespace Mmx200Companion.Core.Device;

/// <summary>The HID collections of the dongle, each identified by its usage page.</summary>
public enum HidChannel
{
    /// <summary>Vendor collection, usage page 0xFF99.</summary>
    VendorCommand,

    /// <summary>Vendor collection, usage page 0xFF90.</summary>
    VendorStatus,

    /// <summary>Media controls, usage page 0x000C.</summary>
    Consumer,

    /// <summary>Telephony, usage page 0x000B.</summary>
    Telephony,
}
