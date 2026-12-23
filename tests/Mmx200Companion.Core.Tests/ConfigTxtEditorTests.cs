using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Tests;

public class ConfigTxtEditorTests
{
    private const string Include = "Include: mmx200-companion.txt";
    private const string Bom = "\uFEFF";
    private const string BomLine = Bom + "# MMX 200 Companion";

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
    [InlineData("\uFEFF")]
    [InlineData("\uFEFFPreamp: -3 dB")]
    [InlineData("\uFEFFInclude: mmx200-companion.txt")]
    [InlineData("\uFEFFinclude: mmx200-companion.txt\n")]
    [InlineData("\uFEFF# only a comment")]
    [InlineData("\uFEFF\r\nPreamp: -3 dB\r\n")]
    [InlineData("include: mmx200-companion.txt")]
    [InlineData("\r\n\r\n# only a comment")]
    public void Is_idempotent(string content)
    {
        var once = ConfigTxtEditor.EnsureIncludeFirst(content);

        Assert.Equal(once, ConfigTxtEditor.EnsureIncludeFirst(once));
    }

    [Theory]
    [InlineData("Include: mmx200-companion.txt\r\nPreamp: -3 dB")]
    [InlineData("# mine\r\n\r\n  # more\r\nInclude: mmx200-companion.txt\r\nPreamp: -3 dB\r\n")]
    [InlineData("\uFEFF# mine\r\n\r\nInclude: mmx200-companion.txt\r\nPreamp: -3 dB\r\n")]
    [InlineData("\uFEFF\nInclude: mmx200-companion.txt")]
    [InlineData(" \tInclude \t:\t MMX200-Companion.TXT  \r\nPreamp: -3 dB\r\n")]
    [InlineData("Include:mmx200-companion.txt\nPreamp: -3 dB\n")]
    [InlineData("include: mmx200-companion.txt\r\nInclude: mmx200-companion.txt\r\nPreamp: -3 dB\r\n")]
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
                "Preamp: -3 dB\r\n" + Include + "\r\n\r\n  Include:MMX200-companion.TXT \r\nDevice: all\r\n"));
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

    // Equalizer APO ignores lines whose command has another case, and does not find a file whose name
    // ends with a tab.
    [Theory]
    [InlineData("include: mmx200-companion.txt\r\n")]
    [InlineData("INCLUDE: mmx200-companion.txt\r\nPreamp: -3 dB\r\n")]
    [InlineData("Include: mmx200-companion.txt\t\r\n")]
    [InlineData("Include mmx200-companion.txt\r\n")]
    public void Include_that_equalizer_apo_does_not_understand_is_kept_and_does_not_count(string content)
    {
        Assert.Equal(Include + "\r\n" + content, ConfigTxtEditor.EnsureIncludeFirst(content));
    }

    // Equalizer APO takes the mark for a part of the first line and does not understand that line.
    [Theory]
    [InlineData("Preamp: -3 dB\r\nDevice: all\r\n", "Preamp: -3 dB\r\nDevice: all\r\n")]
    [InlineData("Preamp: -3 dB", "Preamp: -3 dB")]
    [InlineData("Preamp: -3 dB\r\nInclude: mmx200-companion.txt\r\n", "Preamp: -3 dB\r\n")]
    [InlineData("Include: mmx200-companion.txt\r\nPreamp: -3 dB\r\n", "Preamp: -3 dB\r\n")]
    [InlineData("include: mmx200-companion.txt\r\n", "include: mmx200-companion.txt\r\n")]
    public void Line_with_bom_becomes_a_comment_followed_by_the_include(string content, string expectedRest)
    {
        var result = ConfigTxtEditor.EnsureIncludeFirst(Bom + content);

        Assert.Equal(BomLine + "\r\n" + Include + "\r\n" + expectedRest, result);
        Assert.DoesNotContain(result.Split('\n'), line => line.StartsWith(Bom + "Include", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("# mine\nPreamp: -3 dB\n", "# mine\nInclude: mmx200-companion.txt\nPreamp: -3 dB\n")]
    [InlineData("\r\nPreamp: -3 dB", "\r\nInclude: mmx200-companion.txt\r\nPreamp: -3 dB")]
    [InlineData("# mine", "# mine\r\nInclude: mmx200-companion.txt")]
    [InlineData("", "\r\nInclude: mmx200-companion.txt\r\n")]
    public void Comment_or_empty_line_with_bom_is_followed_by_the_include(string content, string expected)
    {
        Assert.Equal(Bom + expected, ConfigTxtEditor.EnsureIncludeFirst(Bom + content));
    }

    [Theory]
    [InlineData(
        "\uFEFFPreamp: -3 dB\r\n",
        "\uFEFF# MMX 200 Companion\r\nInclude: mmx200-companion.txt\r\nPreamp: -3 dB\r\n")]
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

    [Theory]
    [InlineData("Include: mmx200-companion.txt", true)]
    [InlineData("Preamp: -3 dB\r\n  Include:MMX200-Companion.txt \r\nDevice: all\r\n", true)]
    [InlineData("\uFEFFInclude: mmx200-companion.txt\n", true)]
    [InlineData("# Include: mmx200-companion.txt", false)]
    [InlineData("include: mmx200-companion.txt", false)]
    [InlineData("Include: example.txt", false)]
    [InlineData("", false)]
    public void HasInclude_finds_the_include_anywhere(string content, bool expected)
    {
        Assert.Equal(expected, ConfigTxtEditor.HasInclude(content));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("\uFEFF", false)]
    [InlineData("Include: mmx200-companion.txt\r\n", false)]
    [InlineData("\uFEFFInclude: mmx200-companion.txt\r\n", false)]
    [InlineData("\uFEFF# mine\r\nInclude: mmx200-companion.txt\r\n", false)]
    [InlineData("# mine\n\n \t\nInclude: mmx200-companion.txt\n  # Preamp: -3 dB\n", false)]
    [InlineData("Include: mmx200-companion.txt\ninclude: mmx200-companion.txt\n", false)] // ignored by Equalizer APO
    [InlineData("Include: mmx200-companion.txt\r\nPreamp: -3 dB", true)]
    [InlineData("Filter 1: ON PK Fc 100 Hz Gain 3 dB Q 1\nInclude: mmx200-companion.txt", true)]
    [InlineData("Include: mmx200-companion.txt\r\n# mine\r\n  Include: mine.txt\r\n", true)]
    [InlineData("\uFEFFPreamp: -3 dB\r\nInclude: mmx200-companion.txt\r\n", true)]
    [InlineData("Preamp: -3 dB", true)]
    public void HasOtherEntries_finds_active_lines_apart_from_our_include(string content, bool expected)
    {
        Assert.Equal(expected, ConfigTxtEditor.HasOtherEntries(content));
    }

    // Once we have commented them out. Whoever enables them again does hear them.
    [Fact]
    public void Factory_lines_are_other_entries_only_while_they_are_active()
    {
        Assert.True(ConfigTxtEditor.HasOtherEntries(Include + "\r\n" + Fixture));
        Assert.False(ConfigTxtEditor.HasOtherEntries(
            Include + "\r\n" + ConfigTxtEditor.DisableFactoryDefaults(Fixture)));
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
    public void Include_that_equalizer_apo_ignores_does_not_matter_for_factory_default()
    {
        Assert.True(ConfigTxtEditor.IsFactoryDefault("include: mmx200-companion.txt\r\n" + Fixture));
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
