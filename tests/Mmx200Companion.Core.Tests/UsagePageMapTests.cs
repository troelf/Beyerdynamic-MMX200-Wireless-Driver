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

    [Theory]
    [InlineData(HidChannel.VendorCommand, 0xFF99)]
    [InlineData(HidChannel.VendorStatus, 0xFF90)]
    [InlineData(HidChannel.Consumer, 0x000C)]
    [InlineData(HidChannel.Telephony, 0x000B)]
    public void Maps_channels_back_to_usage_pages(HidChannel channel, ushort expected)
    {
        Assert.Equal(expected, UsagePageMap.ToUsagePage(channel));
    }

    [Fact]
    public void Every_channel_survives_the_round_trip()
    {
        foreach (var channel in Enum.GetValues<HidChannel>())
            Assert.Equal(channel, UsagePageMap.FromUsagePage(UsagePageMap.ToUsagePage(channel)));
    }
}
