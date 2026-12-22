using Mmx200Companion.Core.Audio;
using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Tests;

public class VolumeGuardTests
{
    private static readonly AppSettings LimitOf50 = new() { VolumeGuardEnabled = true, VolumeGuardPercent = 50 };

    [Fact]
    public void Disabled_guard_does_nothing()
    {
        var output = new FakeVolume(1.0f);

        Assert.False(VolumeGuard.Apply(output, LimitOf50 with { VolumeGuardEnabled = false }));

        Assert.Equal(1.0f, output.Level);
        Assert.False(output.WasSet);
    }

    [Fact]
    public void Lowers_level_above_limit()
    {
        var output = new FakeVolume(1.0f);

        Assert.True(VolumeGuard.Apply(output, LimitOf50));

        Assert.Equal(0.5f, output.Level);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.2f)]
    public void Leaves_level_at_or_below_limit(float level)
    {
        var output = new FakeVolume(level);

        Assert.False(VolumeGuard.Apply(output, LimitOf50));

        Assert.Equal(level, output.Level);
        Assert.False(output.WasSet);
    }

    // Windows does not always return exactly the level that was set.
    [Fact]
    public void Leaves_level_that_only_rounding_puts_above_limit()
    {
        var output = new FakeVolume(0.504f);

        Assert.False(VolumeGuard.Apply(output, LimitOf50));

        Assert.False(output.WasSet);
    }

    [Fact]
    public void Lowers_level_just_beyond_rounding()
    {
        var output = new FakeVolume(0.51f);

        Assert.True(VolumeGuard.Apply(output, LimitOf50));

        Assert.Equal(0.5f, output.Level);
    }

    [Fact]
    public void Null_output_is_tolerated()
    {
        Assert.False(VolumeGuard.Apply(null, LimitOf50));
    }

    private sealed class FakeVolume(float level) : IVolumeControl
    {
        private float _level = level;

        public bool WasSet { get; private set; }

        public float Level
        {
            get => _level;
            set
            {
                _level = value;
                WasSet = true;
            }
        }

        public bool Muted { get; set; }

        public event Action? Changed { add { } remove { } }
    }
}
