using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.Tests;

public class UsagePageMapTests
{
    [Theory]
    [InlineData(0xFF99, HidChannel.VendorCommand)]
    [InlineData(0xFF90, HidChannel.VendorStatus)]
    [InlineData(0x000C, HidChannel.Consumer)]
    [InlineData(0x000B, HidChannel.Telephony)]
    [InlineData(0x0001, null)]
    public void Maps_usage_pages(ushort page, HidChannel? expected)
    {
        Assert.Equal(expected, UsagePageMap.FromUsagePage(page));
    }
}
