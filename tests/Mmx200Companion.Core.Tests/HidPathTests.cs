using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.Tests;

public class HidPathTests
{
    [Fact]
    public void Parses_ids_from_path()
    {
        const string path =
            @"\\?\hid#vid_2e50&pid_002f&mi_00&col02#8&1cb5be5f&0&0001#{4d1e55b2-f16f-11cf-88cb-001111000030}";

        Assert.True(HidPath.TryParseIds(path, out var vid, out var pid));

        Assert.Equal(0x2E50, vid);
        Assert.Equal(0x002F, pid);
    }

    [Fact]
    public void Parses_uppercase_path()
    {
        const string path =
            @"\\?\HID#VID_2E50&PID_002F&MI_00&COL02#8&1CB5BE5F&0&0001#{4D1E55B2-F16F-11CF-88CB-001111000030}";

        Assert.True(HidPath.TryParseIds(path, out var vid, out var pid));

        Assert.Equal(0x2E50, vid);
        Assert.Equal(0x002F, pid);
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"\\?\hid#converteddevice&col01#5&1a2b3c4d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}")]
    [InlineData(@"\\?\hid#vid_2e50&mi_00&col02#8&1cb5be5f&0&0001#{4d1e55b2-f16f-11cf-88cb-001111000030}")]
    [InlineData(@"\\?\hid#vid_2e5&pid_002f&mi_00#8&1cb5be5f&0&0001#{4d1e55b2-f16f-11cf-88cb-001111000030}")]
    public void Rejects_path_without_ids(string path)
    {
        Assert.False(HidPath.TryParseIds(path, out var vid, out var pid));

        Assert.Equal(0, vid);
        Assert.Equal(0, pid);
    }
}
