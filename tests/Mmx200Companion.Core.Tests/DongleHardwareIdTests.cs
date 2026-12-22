using Mmx200Companion.Core.Audio;

namespace Mmx200Companion.Core.Tests;

public class DongleHardwareIdTests
{
    [Theory]
    [InlineData(@"{1}.USB\VID_2E50&PID_002F&MI_01\7&1FCE005&0&0001")]
    [InlineData(@"{1}.usb\vid_2e50&pid_002f&mi_01\7&1fce005&0&0001")]
    public void Recognizes_the_dongle(string value)
    {
        Assert.True(DongleHardwareId.IsIn(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"{1}.USB\VID_2E50&PID_0030&MI_01\7&1FCE005&0&0001")]
    [InlineData(@"{1}.USB\VID_046D&PID_002F&MI_02\9&2743E9&0&0002")]
    [InlineData(@"{1}.HDAUDIO\FUNC_01&VEN_10DE&DEV_00AB&SUBSYS_10DE0000&REV_1001\5&18741804&0&0001")]
    public void Ignores_other_devices(string? value)
    {
        Assert.False(DongleHardwareId.IsIn(value));
    }
}
