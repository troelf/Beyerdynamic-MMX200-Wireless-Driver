using Mmx200Companion.Core;

namespace Mmx200Companion.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void Solution_builds()
    {
        Assert.Equal("Mmx200Companion.Core", typeof(CoreAssembly).Assembly.GetName().Name);
    }
}
