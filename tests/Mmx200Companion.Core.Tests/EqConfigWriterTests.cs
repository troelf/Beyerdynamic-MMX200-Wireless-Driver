using System.Globalization;
using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Tests;

public class EqConfigWriterTests
{
    private const string Header = "# MMX 200 Companion - generated file, changes will be overwritten\r\n";
    private const string OutputGuid = "{03974355-2716-4cb8-9290-1a61678792d3}";
    private const string MicGuid = "{82b1f11e-6a46-44bf-b0a9-4649a0b67b07}";

    [Fact]
    public void Both_sides_disabled_gives_header_only()
    {
        var profile = Profile(-3, 2.5);

        var text = EqConfigWriter.Build(Off(OutputGuid, profile), Off(MicGuid, profile));

        Assert.Equal(Header, text);
    }

    [Fact]
    public void Output_block_has_device_preamp_and_filters()
    {
        var profile = new EqProfile("Bass", -3, [2.5, -4, 0, 0, 0, 0, 0, 0, 0, 0]);

        var text = EqConfigWriter.Build(On(OutputGuid, profile), Off(MicGuid, profile));

        Assert.Equal(
            "# MMX 200 Companion - generated file, changes will be overwritten\r\n" +
            "Device: {03974355-2716-4cb8-9290-1a61678792d3}\r\n" +
            "Preamp: -3 dB\r\n" +
            "Filter 1: ON PK Fc 31 Hz Gain 2.5 dB Q 1.41\r\n" +
            "Filter 2: ON PK Fc 62 Hz Gain -4 dB Q 1.41\r\n",
            text);
    }

    [Fact]
    public void Zero_gain_bands_are_skipped_and_numbering_is_dense()
    {
        var profile = new EqProfile("Gaps", -1, [0, 1, 0, 0, -2, 0, 0, 0, 0, 3]);

        var text = EqConfigWriter.Build(On(OutputGuid, profile), Off(MicGuid, profile));

        Assert.Equal(
            Header +
            $"Device: {OutputGuid}\r\n" +
            "Preamp: -1 dB\r\n" +
            "Filter 1: ON PK Fc 62 Hz Gain 1 dB Q 1.41\r\n" +
            "Filter 2: ON PK Fc 500 Hz Gain -2 dB Q 1.41\r\n" +
            "Filter 3: ON PK Fc 16000 Hz Gain 3 dB Q 1.41\r\n",
            text);
    }

    [Fact]
    public void Zero_preamp_is_omitted()
    {
        var profile = Profile(0, 3);

        var text = EqConfigWriter.Build(On(OutputGuid, profile), Off(MicGuid, profile));

        Assert.Equal(
            Header +
            $"Device: {OutputGuid}\r\n" +
            "Filter 1: ON PK Fc 31 Hz Gain 3 dB Q 1.41\r\n",
            text);
    }

    [Fact]
    public void Preamp_alone_still_makes_a_block()
    {
        var profile = Profile(-6);

        var text = EqConfigWriter.Build(On(OutputGuid, profile), Off(MicGuid, profile));

        Assert.Equal(Header + $"Device: {OutputGuid}\r\nPreamp: -6 dB\r\n", text);
    }

    [Fact]
    public void All_zero_enabled_profile_emits_no_block()
    {
        var flat = Profile(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        var text = EqConfigWriter.Build(On(OutputGuid, flat), On(MicGuid, flat));

        Assert.Equal(Header, text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_guid_emits_no_block(string? missing)
    {
        var profile = Profile(0, 3);

        var text = EqConfigWriter.Build(On(missing, profile), On(MicGuid, profile));

        Assert.Equal(
            Header +
            $"Device: {MicGuid}\r\n" +
            "Filter 1: ON PK Fc 31 Hz Gain 3 dB Q 1.41\r\n",
            text);
    }

    [Fact]
    public void Uses_dot_decimal_under_german_culture()
    {
        var profile = Profile(-1.5, 2.5);
        var previous = CultureInfo.CurrentCulture;

        string text;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("2,5", 2.5.ToString()); // guards against a test that cannot fail
            text = EqConfigWriter.Build(On(OutputGuid, profile), Off(MicGuid, profile));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Equal(
            Header +
            $"Device: {OutputGuid}\r\n" +
            "Preamp: -1.5 dB\r\n" +
            "Filter 1: ON PK Fc 31 Hz Gain 2.5 dB Q 1.41\r\n",
            text);
    }

    [Fact]
    public void Output_block_comes_before_mic_block()
    {
        var text = EqConfigWriter.Build(On(OutputGuid, Profile(-2, 1)), On(MicGuid, Profile(4, 0, 5)));

        Assert.Equal(
            Header +
            $"Device: {OutputGuid}\r\n" +
            "Preamp: -2 dB\r\n" +
            "Filter 1: ON PK Fc 31 Hz Gain 1 dB Q 1.41\r\n" +
            $"Device: {MicGuid}\r\n" +
            "Preamp: 4 dB\r\n" +
            "Filter 1: ON PK Fc 62 Hz Gain 5 dB Q 1.41\r\n",
            text);
    }

    [Fact]
    public void Uses_crlf_line_endings()
    {
        var profile = Profile(-3, 2.5, -4);

        var text = EqConfigWriter.Build(On(OutputGuid, profile), On(MicGuid, profile));

        Assert.EndsWith("\r\n", text);
        var withoutPairs = text.Replace("\r\n", "");
        Assert.DoesNotContain('\r', withoutPairs);
        Assert.DoesNotContain('\n', withoutPairs);
    }

    [Fact]
    public void Values_have_at_most_two_decimals_and_what_rounds_to_zero_counts_as_zero()
    {
        var profile = Profile(-0.004, 0.004, -0.004, 1.236, 1.999, -0.006, 0.25);

        var text = EqConfigWriter.Build(On(OutputGuid, profile), Off(MicGuid, profile));

        Assert.Equal(
            Header +
            $"Device: {OutputGuid}\r\n" +
            "Filter 1: ON PK Fc 125 Hz Gain 1.24 dB Q 1.41\r\n" +
            "Filter 2: ON PK Fc 250 Hz Gain 2 dB Q 1.41\r\n" +
            "Filter 3: ON PK Fc 500 Hz Gain -0.01 dB Q 1.41\r\n" +
            "Filter 4: ON PK Fc 1000 Hz Gain 0.25 dB Q 1.41\r\n",
            text);
    }

    [Fact]
    public void Profiles_are_normalized_before_use()
    {
        var profile = Profile(-40, 20, -20, double.NaN); // out of range, not a number and too short

        var text = EqConfigWriter.Build(On(OutputGuid, profile), Off(MicGuid, profile));

        Assert.Equal(
            Header +
            $"Device: {OutputGuid}\r\n" +
            "Preamp: -24 dB\r\n" +
            "Filter 1: ON PK Fc 31 Hz Gain 12 dB Q 1.41\r\n" +
            "Filter 2: ON PK Fc 62 Hz Gain -12 dB Q 1.41\r\n",
            text);
    }

    private static EqSide On(string? guid, EqProfile profile) => new(guid, true, profile);

    private static EqSide Off(string? guid, EqProfile profile) => new(guid, false, profile);

    // The gains start at the lowest band; bands without a value are 0 dB.
    private static EqProfile Profile(double preampDb, params double[] gainsDb) => new("Test", preampDb, gainsDb);
}
