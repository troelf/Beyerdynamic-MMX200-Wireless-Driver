using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Tests;

public class AutostartPolicyTests
{
    [Theory]
    [InlineData(false, false, true)] // the normal start
    [InlineData(true, false, false)] // a build under development
    [InlineData(false, true, false)] // an automated check of the published app
    [InlineData(true, true, false)]
    public void Only_a_normal_start_of_a_release_build_uses_the_autostart_of_Windows(
        bool isDebugBuild, bool exitsByItself, bool expected) =>
        Assert.Equal(expected, AutostartPolicy.UsesWindows(isDebugBuild, exitsByItself));
}
