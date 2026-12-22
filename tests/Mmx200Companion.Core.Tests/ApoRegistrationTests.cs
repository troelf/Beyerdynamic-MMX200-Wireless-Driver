using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Tests;

public class ApoRegistrationTests
{
    private const string PreMix = "{EACD2258-FCAC-4FF4-B36D-419E924A6D79}";
    private const string PostMix = "{EC1CC9CE-FAED-4822-828A-82A81A6F018F}";
    private const string FxGuid = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d}";

    [Theory]
    [InlineData(@"C:\APO\config", true, true)]
    [InlineData(@"C:\APO\config", false, false)]
    [InlineData(null, true, false)]
    [InlineData("", true, false)]
    [InlineData("  ", true, false)]
    public void Installed_needs_a_config_path_that_exists(string? configPath, bool exists, bool expected)
    {
        Assert.Equal(expected, ApoRegistration.IsInstalled(configPath, path => exists && path == configPath));
    }

    [Theory]
    [InlineData(",1", PreMix)]  // LFX
    [InlineData(",2", PostMix)] // GFX
    [InlineData(",5", PreMix)]  // SFX
    [InlineData(",6", PostMix)] // MFX
    [InlineData(",7", PostMix)] // EFX
    [InlineData(",5", "{eacd2258-fcac-4ff4-b36d-419e924a6d79}")]
    public void Endpoint_with_a_class_of_equalizer_apo_is_enabled(string property, string clsid)
    {
        Assert.True(IsEnabled(new() { [FxGuid + property] = clsid }));
    }

    // The values of the dongle without Equalizer APO.
    [Fact]
    public void Endpoint_with_other_effects_only_is_not_enabled()
    {
        Assert.False(IsEnabled(new()
        {
            [FxGuid + ",5"] = "{C9453E73-8C5C-4463-9984-AF8BAB2F5447}",
            [FxGuid + ",6"] = "{13AB3EBD-137E-4903-9D89-60BE8277FD17}",
        }));
    }

    [Fact]
    public void Other_effects_in_front_do_not_hide_equalizer_apo()
    {
        Assert.True(IsEnabled(new()
        {
            [FxGuid + ",5"] = "{C9453E73-8C5C-4463-9984-AF8BAB2F5447}",
            [FxGuid + ",7"] = PostMix,
        }));
    }

    [Fact]
    public void Endpoint_without_effects_is_not_enabled()
    {
        Assert.False(IsEnabled([]));
    }

    [Fact]
    public void Unusable_and_unrelated_values_are_ignored()
    {
        Assert.False(IsEnabled(new()
        {
            [FxGuid + ",1"] = "",
            [FxGuid + ",2"] = "no GUID",
            [FxGuid + ",3"] = PreMix, // the class of a settings page, not of an effect
        }));
    }

    private static bool IsEnabled(Dictionary<string, string> fxValues) =>
        ApoRegistration.IsEnabled(fxValues.GetValueOrDefault);
}
