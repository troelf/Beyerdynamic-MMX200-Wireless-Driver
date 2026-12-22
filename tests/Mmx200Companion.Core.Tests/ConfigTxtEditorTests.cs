using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Tests;

public class ConfigTxtEditorTests
{
    private const string Include = "Include: mmx200-companion.txt";
    private const string Bom = "\uFEFF";

    private static readonly string Fixture =
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "config-default.txt"));

    [Fact]
    public void Adds_include_as_first_line()
    {
        Assert.Equal(
            Include + "\r\n# mine\r\nPreamp: -3 dB\r\n",
            ConfigTxtEditor.EnsureIncludeFirst("# mine\r\nPreamp: -3 dB\r\n"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Preamp: -3 dB\r\n")]
    [InlineData("Preamp: -3 dB\nInclude: mmx200-companion.txt")]
    [InlineData("\uFEFFPreamp: -3 dB")]
    [InlineData("\r\n\r\n# only a comment")]
    public void Is_idempotent(string content)
    {
        var once = ConfigTxtEditor.EnsureIncludeFirst(content);

        Assert.Equal(once, ConfigTxtEditor.EnsureIncludeFirst(once));
    }

    [Theory]
    [InlineData("Include: mmx200-companion.txt\r\nPreamp: -3 dB")]
    [InlineData("# mine\r\n\r\n  # more\r\nInclude: mmx200-companion.txt\r\nPreamp: -3 dB\r\n")]
    [InlineData("\uFEFFInclude: mmx200-companion.txt")]
    [InlineData(" \tINCLUDE: MMX200-Companion.txt \r\nPreamp: -3 dB\r\n")]
    public void Content_with_include_as_first_active_line_stays_unchanged(string content)
    {
        Assert.Equal(content, ConfigTxtEditor.EnsureIncludeFirst(content));
    }

    [Fact]
    public void Moves_include_from_below_to_top()
    {
        Assert.Equal(
            Include + "\r\nPreamp: -3 dB\r\n\r\nDevice: all\r\n",
            ConfigTxtEditor.EnsureIncludeFirst(
                "Preamp: -3 dB\r\n" + Include + "\r\n\r\n  include: MMX200-companion.TXT\t\r\nDevice: all\r\n"));
    }

    // Included twice, the filters would also be applied twice.
    [Fact]
    public void Removes_further_includes_below_the_first_line()
    {
        Assert.Equal(
            "# mine\r\n" + Include + "\r\nPreamp: -3 dB\r\n",
            ConfigTxtEditor.EnsureIncludeFirst(
                "# mine\r\n" + Include + "\r\nPreamp: -3 dB\r\n" + Include + "\r\n"));
    }

    [Theory]
    [InlineData("\uFEFFPreamp: -3 dB\r\n", "\uFEFFInclude: mmx200-companion.txt\r\nPreamp: -3 dB\r\n")]
    [InlineData("A: 1\r\n\r\n B: 2 \r\n", "Include: mmx200-companion.txt\r\nA: 1\r\n\r\n B: 2 \r\n")]
    [InlineData("A: 1\r\nB: 2", "Include: mmx200-companion.txt\r\nA: 1\r\nB: 2")]
    public void Preserves_bom_crlf_and_missing_final_newline(string content, string expected)
    {
        Assert.Equal(expected, ConfigTxtEditor.EnsureIncludeFirst(content));
    }

    [Fact]
    public void Final_newline_stays_missing_when_the_include_was_the_last_line()
    {
        Assert.Equal(
            Include + "\r\nA: 1\r\nB: 2",
            ConfigTxtEditor.EnsureIncludeFirst("A: 1\r\nB: 2\r\n" + Include));
    }

    [Fact]
    public void Preserves_lf_only_files()
    {
        Assert.Equal(
            Include + "\nPreamp: -3 dB\n\nDevice: all\n",
            ConfigTxtEditor.EnsureIncludeFirst("Preamp: -3 dB\n\nDevice: all\n"));
    }

    [Theory]
    [InlineData("A: 1\nB: 2\nC: 3\r\n", "\n")]
    [InlineData("A: 1\r\nB: 2\r\nC: 3\n", "\r\n")]
    [InlineData("A: 1", "\r\n")]
    public void Include_gets_the_line_ending_that_prevails(string content, string lineEnding)
    {
        Assert.Equal(Include + lineEnding + content, ConfigTxtEditor.EnsureIncludeFirst(content));
    }

    [Theory]
    [InlineData("# Include: mmx200-companion.txt\r\n")]
    [InlineData("  #Include: mmx200-companion.txt\r\n")]
    public void Commented_include_does_not_count(string content)
    {
        Assert.Equal(Include + "\r\n" + content, ConfigTxtEditor.EnsureIncludeFirst(content));
    }

    [Fact]
    public void Empty_file_becomes_single_include_line()
    {
        Assert.Equal(Include + "\r\n", ConfigTxtEditor.EnsureIncludeFirst(""));
    }

    // Also checks that the lines known to the editor are those of the file.
    [Fact]
    public void Fixture_is_factory_default()
    {
        Assert.True(ConfigTxtEditor.IsFactoryDefault(Fixture));
    }

    [Fact]
    public void Blanks_comments_bom_and_our_include_do_not_matter_for_factory_default()
    {
        var content = Bom + "# mine\n\n" + Include + "\n" + Fixture.Replace("\r\n", " \n\t") + "\n";

        Assert.True(ConfigTxtEditor.IsFactoryDefault(content));
    }

    [Fact]
    public void Modified_config_is_not_factory_default()
    {
        Assert.False(ConfigTxtEditor.IsFactoryDefault(
            Fixture + "\r\nFilter 1: ON PK Fc 100 Hz Gain 3 dB Q 1"));
        Assert.False(ConfigTxtEditor.IsFactoryDefault(Fixture.Replace("-6 dB", "-5 dB")));
        Assert.False(ConfigTxtEditor.IsFactoryDefault(Fixture.Replace("Preamp:", "# Preamp:")));
        Assert.False(ConfigTxtEditor.IsFactoryDefault(""));
    }

    [Fact]
    public void DisableFactoryDefaults_comments_all_active_lines_of_fixture()
    {
        var lines = Fixture.Split("\r\n");
        Assert.Equal(3, lines.Length); // all of them active

        var disabled = ConfigTxtEditor.DisableFactoryDefaults(Fixture);

        Assert.Equal(string.Join("\r\n", lines.Select(line => "# " + line)), disabled);
        Assert.False(ConfigTxtEditor.IsFactoryDefault(disabled));
    }

    [Fact]
    public void DisableFactoryDefaults_leaves_all_other_lines_untouched()
    {
        Assert.Equal(
            Bom + Include + "\n# note\r\n\n# Preamp: -6 dB\nFilter 1: ON PK Fc 100 Hz Gain 3 dB Q 1\n#   Include: example.txt",
            ConfigTxtEditor.DisableFactoryDefaults(
                Bom + Include + "\n# note\r\n\nPreamp: -6 dB\nFilter 1: ON PK Fc 100 Hz Gain 3 dB Q 1\n  Include: example.txt"));
    }
}
