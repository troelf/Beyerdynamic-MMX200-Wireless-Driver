using System.Globalization;
using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private const string FileName = "settings.json";

    private readonly TempDir _dir = new();
    private readonly List<string> _log = [];

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var settings = Store().Load();

        Assert.True(settings.StartWithWindows);
        Assert.False(settings.VolumeGuardEnabled);
        Assert.Equal(50, settings.VolumeGuardPercent);
        Assert.False(settings.TrustLinkReport);
        Assert.Equal(new EqSelection(false, "Neutral"), settings.OutputEq);
        Assert.Equal(new EqSelection(false, "Neutral"), settings.MicEq);
        Assert.Equal(0.3, settings.SidetoneLevel);
        Assert.False(settings.SidetoneNoticeShown);
        Assert.Null(settings.LastOutputEndpointGuid);
        Assert.Null(settings.LastMicEndpointGuid);
        Assert.False(Directory.Exists(_dir.Path)); // loading creates nothing
        Assert.Empty(_log);
    }

    [Fact]
    public void Roundtrips_all_fields()
    {
        var settings = new AppSettings
        {
            StartWithWindows = false,
            VolumeGuardEnabled = true,
            VolumeGuardPercent = 35,
            TrustLinkReport = true,
            OutputEq = new(true, "Shooter"),
            MicEq = new(true, "Stimme klar"),
            SidetoneLevel = 0.75,
            SidetoneNoticeShown = true,
            LastOutputEndpointGuid = "{03974355-2716-4cb8-9290-1a61678792d3}",
            LastMicEndpointGuid = "{82b1f11e-6a46-44bf-b0a9-4649a0b67b07}",
        };

        Store().Save(settings);

        Assert.Equal(settings, Store().Load());
        Assert.Empty(_log);
    }

    [Fact]
    public void Save_replaces_the_file_and_leaves_no_temp_file()
    {
        Store().Save(new AppSettings { VolumeGuardPercent = 30 });
        Store().Save(new AppSettings { VolumeGuardPercent = 40 });

        Assert.Equal(40, Store().Load().VolumeGuardPercent);
        Assert.Equal(_dir.File(FileName), Assert.Single(Directory.GetFiles(_dir.Path)));
    }

    [Fact]
    public void File_is_indented_and_uses_the_dot_as_decimal_separator()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Store().Save(new AppSettings { SidetoneLevel = 0.25 });
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        var lines = File.ReadAllLines(_dir.File(FileName));

        Assert.Contains("  \"SidetoneLevel\": 0.25,", lines);
    }

    [Fact]
    public void Unknown_properties_are_ignored_and_missing_ones_take_the_defaults()
    {
        _dir.Write(FileName, """{ "TrustLinkReport": true, "FromANewerVersion": { "x": 1 } }""");

        Assert.Equal(new AppSettings { TrustLinkReport = true }, Store().Load());
        Assert.False(File.Exists(_dir.File(FileName + ".bad")));
    }

    [Theory]
    [InlineData("{ \"Start")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\0\0\0\0")]
    [InlineData("{ \"VolumeGuardPercent\": \"laut\" }")]
    public void Corrupt_file_gives_defaults_and_keeps_bad_copy(string content)
    {
        _dir.Write(FileName, content);

        var settings = Store().Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.Equal(content, File.ReadAllText(_dir.File(FileName + ".bad")));
        Assert.False(File.Exists(_dir.File(FileName)));
        Assert.NotEmpty(_log);
    }

    [Fact]
    public void Newer_bad_copy_replaces_the_older_one()
    {
        _dir.Write(FileName + ".bad", "old");
        _dir.Write(FileName, "new");

        Store().Load();

        Assert.Equal("new", File.ReadAllText(_dir.File(FileName + ".bad")));
    }

    [Fact]
    public void Empty_file_gives_defaults()
    {
        _dir.Write(FileName, "");

        Assert.Equal(new AppSettings(), Store().Load());
        Assert.True(File.Exists(_dir.File(FileName + ".bad")));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(4, 5)]
    [InlineData(5, 5)]
    [InlineData(100, 100)]
    [InlineData(101, 100)]
    [InlineData(500, 100)]
    public void Out_of_range_values_are_clamped(int percent, int expected)
    {
        _dir.Write(FileName, $$"""{ "VolumeGuardPercent": {{percent}} }""");
        Assert.Equal(expected, Store().Load().VolumeGuardPercent);

        Store().Save(new AppSettings { VolumeGuardPercent = percent });
        Assert.Contains($"\"VolumeGuardPercent\": {expected},", File.ReadAllText(_dir.File(FileName)));
    }

    [Theory]
    [InlineData("7", 1)]
    [InlineData("-0.5", 0)]
    [InlineData("1e400", 0.3)] // not a finite number: the default
    public void Out_of_range_sidetone_level_is_clamped_on_load(string level, double expected)
    {
        _dir.Write(FileName, $$"""{ "SidetoneLevel": {{level}} }""");

        Assert.Equal(expected, Store().Load().SidetoneLevel);
    }

    [Theory]
    [InlineData(7, "1")]
    [InlineData(-0.5, "0")]
    [InlineData(double.NaN, "0.3")]
    [InlineData(double.PositiveInfinity, "0.3")]
    public void Out_of_range_sidetone_level_is_clamped_on_save(double level, string expected)
    {
        Store().Save(new AppSettings { SidetoneLevel = level });

        Assert.Contains($"\"SidetoneLevel\": {expected},", File.ReadAllText(_dir.File(FileName)));
    }

    [Theory]
    [InlineData("""{ "Enabled": true }""", true)]
    [InlineData("""{ "Enabled": true, "ProfileName": null }""", true)]
    [InlineData("""{ "Enabled": true, "ProfileName": "  " }""", true)]
    [InlineData("null", false)]
    public void Missing_profile_name_becomes_Neutral(string selection, bool enabled)
    {
        _dir.Write(FileName, $$"""{ "OutputEq": {{selection}}, "MicEq": {{selection}} }""");

        var settings = Store().Load();

        Assert.Equal(new EqSelection(enabled, "Neutral"), settings.OutputEq);
        Assert.Equal(new EqSelection(enabled, "Neutral"), settings.MicEq);
    }

    [Fact]
    public void Blank_profile_name_is_not_saved()
    {
        Store().Save(new AppSettings { OutputEq = new(true, ""), MicEq = null! });

        var text = File.ReadAllText(_dir.File(FileName));

        Assert.DoesNotContain("\"ProfileName\": \"\"", text);
        Assert.DoesNotContain("\"MicEq\": null", text);
    }

    // They go into a file of Equalizer APO as they are.
    [Theory]
    [InlineData("null", null)]
    [InlineData("\"\"", null)]
    [InlineData("\"Speakers\"", null)]
    [InlineData("\"03974355-2716-4cb8-9290-1a61678792d3\"", null)]
    [InlineData("\"{0.0.0.00000000}.{03974355-2716-4cb8-9290-1a61678792d3}\"", null)]
    [InlineData("\"{03974355-2716-4cb8-9290-1a61678792d3}\\r\\nPreamp: 9 dB\"", null)]
    [InlineData("\"{03974355-2716-4CB8-9290-1A61678792D3}\"", "{03974355-2716-4cb8-9290-1a61678792d3}")]
    public void Only_a_guid_in_braces_is_taken_for_an_endpoint(string stored, string? expected)
    {
        _dir.Write(FileName, $$"""{ "LastOutputEndpointGuid": {{stored}}, "LastMicEndpointGuid": {{stored}} }""");

        var settings = Store().Load();

        Assert.Equal(expected, settings.LastOutputEndpointGuid);
        Assert.Equal(expected, settings.LastMicEndpointGuid);
    }

    [Fact]
    public void Last_load_tells_what_came_of_it()
    {
        var store = Store();
        Assert.Null(store.LastLoad);

        store.Load();
        Assert.Equal(LoadResult.Missing, store.LastLoad);

        _dir.Write(FileName, "{}");
        store.Load();
        Assert.Equal(LoadResult.Stored, store.LastLoad);

        using (File.Open(_dir.File(FileName), FileMode.Open, FileAccess.Read, FileShare.None))
            store.Load();
        Assert.Equal(LoadResult.Unreadable, store.LastLoad);

        _dir.Write(FileName, "{ \"Start");
        using (File.Open(_dir.File(FileName), FileMode.Open, FileAccess.Read, FileShare.Read))
            store.Load();
        Assert.Equal(LoadResult.Unreadable, store.LastLoad); // it is still there

        store.Load();
        Assert.Equal(LoadResult.Corrupt, store.LastLoad);
    }

    [Fact]
    public void Unreadable_file_gives_defaults_and_stays_as_it_is()
    {
        Store().Save(new AppSettings { VolumeGuardPercent = 30 });

        AppSettings loaded;
        using (File.Open(_dir.File(FileName), FileMode.Open, FileAccess.Read, FileShare.None))
            loaded = Store().Load();

        Assert.Equal(new AppSettings(), loaded);
        Assert.NotEmpty(_log);
        Assert.False(File.Exists(_dir.File(FileName + ".bad")));
        Assert.Equal(30, Store().Load().VolumeGuardPercent);
    }

    [Fact]
    public void First_save_after_an_unreadable_file_keeps_a_copy_of_it()
    {
        const string original = """{ "VolumeGuardPercent": 30 }""";
        _dir.Write(FileName, original);
        _dir.Write(FileName + ".bad", "older");
        var store = StoreThatCouldNotRead();
        _log.Clear();

        store.Save(new AppSettings { VolumeGuardPercent = 40 });
        store.Save(new AppSettings { VolumeGuardPercent = 45 });

        Assert.Equal(original, File.ReadAllText(_dir.File(FileName + ".bad")));
        Assert.Equal(45, Store().Load().VolumeGuardPercent);
        Assert.Contains(".bad", Assert.Single(_log));
    }

    [Fact]
    public void Unreadable_file_is_not_replaced_until_it_can_be_copied()
    {
        const string original = """{ "VolumeGuardPercent": 30 }""";
        _dir.Write(FileName, original);
        var store = StoreThatCouldNotRead();

        // A folder with the name of the copy: only copying fails, saving would work.
        Directory.CreateDirectory(_dir.File(FileName + ".bad"));
        store.Save(new AppSettings { VolumeGuardPercent = 40 });

        Assert.Equal(original, File.ReadAllText(_dir.File(FileName)));

        Directory.Delete(_dir.File(FileName + ".bad"));
        store.Save(new AppSettings { VolumeGuardPercent = 40 });

        Assert.Equal(original, File.ReadAllText(_dir.File(FileName + ".bad")));
        Assert.Equal(40, Store().Load().VolumeGuardPercent);
    }

    [Fact]
    public void Corrupt_file_that_could_not_be_moved_is_kept_by_the_first_save()
    {
        _dir.Write(FileName, "{ \"Start");
        var store = Store();
        using (File.Open(_dir.File(FileName), FileMode.Open, FileAccess.Read, FileShare.Read))
            store.Load();

        store.Save(new AppSettings { VolumeGuardPercent = 40 });

        Assert.Equal("{ \"Start", File.ReadAllText(_dir.File(FileName + ".bad")));
        Assert.Equal(40, Store().Load().VolumeGuardPercent);
    }

    [Fact]
    public void No_copy_is_kept_once_the_file_has_been_read()
    {
        _dir.Write(FileName, """{ "VolumeGuardPercent": 30 }""");
        var store = StoreThatCouldNotRead();

        store.Save(store.Load() with { TrustLinkReport = true });

        Assert.Equal(new AppSettings { VolumeGuardPercent = 30, TrustLinkReport = true }, Store().Load());
        Assert.False(File.Exists(_dir.File(FileName + ".bad")));
    }

    [Fact]
    public void Unreadable_file_that_is_gone_by_now_does_not_prevent_saving()
    {
        _dir.Write(FileName, "{}");
        var store = StoreThatCouldNotRead();
        File.Delete(_dir.File(FileName));

        store.Save(new AppSettings { VolumeGuardPercent = 40 });

        Assert.Equal(40, Store().Load().VolumeGuardPercent);
        Assert.False(File.Exists(_dir.File(FileName + ".bad")));
    }

    [Fact]
    public void Failed_save_is_reported_and_does_not_throw()
    {
        // A file where the directory should be: nothing can be created in it.
        File.WriteAllText(_dir.Path, "");

        Store().Save(new AppSettings());

        Assert.NotEmpty(_log);
    }

    [Fact]
    public void Log_is_optional()
    {
        _dir.Write(FileName, "{ \"Start");

        Assert.Equal(new AppSettings(), new SettingsStore(_dir.Path).Load());
    }

    private SettingsStore Store() => new(_dir.Path, _log.Add);

    // As when another program, such as a virus scanner or a backup, just has the file open.
    private SettingsStore StoreThatCouldNotRead()
    {
        var store = Store();
        using (File.Open(_dir.File(FileName), FileMode.Open, FileAccess.Read, FileShare.None))
            store.Load();

        return store;
    }
}
