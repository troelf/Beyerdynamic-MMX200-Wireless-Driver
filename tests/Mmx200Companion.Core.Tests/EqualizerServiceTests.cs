using System.Text;
using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.Tests.Fakes;

namespace Mmx200Companion.Core.Tests;

public sealed class EqualizerServiceTests : IDisposable
{
    private const string OutputGuid = "{03974355-2716-4cb8-9290-1a61678792d3}";
    private const string MicGuid = "{82b1f11e-6a46-44bf-b0a9-4649a0b67b07}";
    private const string EqFile = "mmx200-companion.txt";
    private const string ConfigFile = "config.txt";
    private const string BackupFile = "config.txt.mmx200-backup";
    private const string Include = "Include: mmx200-companion.txt";

    private static readonly EqSide Output = new(OutputGuid, true, new("Bass", -3, [0, 12]));
    private static readonly EqSide Mic = new(MicGuid, false, new("Neutral", 0, []));

    private static readonly byte[] Fixture =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "config-default.txt"));

    private readonly TempDir _dir = new();
    private readonly List<string> _log = [];
    private readonly FakeLocator _locator;

    public EqualizerServiceTests()
    {
        Directory.CreateDirectory(_dir.Path);
        _locator = new() { Status = new(true, _dir.Path, true, false) };
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Status_is_the_result_of_the_last_refresh()
    {
        var service = new EqualizerService(_locator);
        Assert.Equal(new ApoStatus(false, null, false, false), service.Status);

        service.Refresh(OutputGuid, MicGuid);

        Assert.Equal(new ApoStatus(true, _dir.Path, true, false), service.Status);
        Assert.Equal((OutputGuid, MicGuid), _locator.Asked);
    }

    [Fact]
    public void Apply_without_installation_writes_nothing()
    {
        _locator.Status = new(false, _dir.Path, false, false);

        var service = Service();
        service.Apply(Output, Mic);

        Assert.Empty(Files());
        Assert.Null(service.LastError);
    }

    [Fact]
    public void Apply_before_the_first_refresh_writes_nothing()
    {
        new EqualizerService(_locator).Apply(Output, Mic);

        Assert.Empty(Files());
    }

    [Fact]
    public void First_apply_creates_backup_include_and_eq_file()
    {
        WriteConfig(Fixture);

        var service = Service();
        service.Apply(Output, Mic);

        Assert.Equal([ConfigFile, BackupFile, EqFile], Files());
        Assert.Equal(EqConfigWriter.Build(Output, Mic), Read(EqFile));
        Assert.Equal(Fixture, File.ReadAllBytes(_dir.File(BackupFile)));

        var factoryLines = Encoding.ASCII.GetString(Fixture).Split("\r\n");
        Assert.Equal(
            Include + "\r\n" + string.Join("\r\n", factoryLines.Select(line => "# " + line)),
            Read(ConfigFile));

        Assert.Null(service.LastError);
        Assert.Empty(_log);
    }

    [Fact]
    public void Missing_config_txt_is_created_without_backup()
    {
        Service().Apply(Output, Mic);

        Assert.Equal([ConfigFile, EqFile], Files());
        Assert.Equal(Include + "\r\n", Read(ConfigFile));
    }

    [Fact]
    public void Backup_is_not_overwritten_on_second_apply()
    {
        WriteConfig(Fixture);
        Service().Apply(Output, Mic);

        WriteConfig("Preamp: -1 dB\r\n"u8); // our line is gone, so that the file has to be changed again
        var service = Service();
        service.Apply(Output, Mic);

        Assert.Equal(Fixture, File.ReadAllBytes(_dir.File(BackupFile)));
        Assert.Equal(Include + "\r\nPreamp: -1 dB\r\n", Read(ConfigFile));
        Assert.Null(service.LastError);
    }

    [Fact]
    public void Modified_config_keeps_foreign_lines()
    {
        var filter = "\r\nFilter 1: ON PK Fc 100 Hz Gain 3 dB Q 1"u8;
        WriteConfig([.. Fixture, .. filter]);

        Service().Apply(Output, Mic);

        Assert.Equal(
            [.. Encoding.ASCII.GetBytes(Include + "\r\n"), .. Fixture, .. filter],
            File.ReadAllBytes(_dir.File(ConfigFile)));
    }

    // UTF-8, the code page of Windows and bytes that are valid in neither.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Foreign_bytes_are_preserved(bool withBom)
    {
        byte[] bomLine = withBom ? [0xEF, 0xBB, 0xBF, .. "# Kopfhörer – ü\r\n"u8] : [];
        byte[] rest = [.. "# Kopfhörer – ü\r\nDevice: "u8, 0xFC, 0x85, 0xA0, 0x81, 0x00, 0xFF, 0x0D, 0x0A, 0x0A, 0xE2];
        WriteConfig([.. bomLine, .. rest]);

        Service().Apply(Output, Mic);

        Assert.Equal(
            [.. bomLine, .. Encoding.ASCII.GetBytes(Include + "\r\n"), .. rest],
            File.ReadAllBytes(_dir.File(ConfigFile)));
    }

    [Fact]
    public void Factory_config_with_bom_is_disabled_and_gets_the_include()
    {
        byte[] bom = [0xEF, 0xBB, 0xBF];
        WriteConfig([.. bom, .. Fixture]);

        Service().Apply(Output, Mic);

        var lines = Encoding.ASCII.GetString(Fixture).Split("\r\n");
        var expected = $"# {lines[0]}\r\n{Include}\r\n# {lines[1]}\r\n# {lines[2]}";
        Assert.Equal([.. bom, .. Encoding.ASCII.GetBytes(expected)], File.ReadAllBytes(_dir.File(ConfigFile)));
    }

    [Fact]
    public void Config_txt_not_rewritten_when_unchanged()
    {
        WriteConfig("Include: mmx200-companion.txt\r\nPreamp: -1 dB\r\n"u8);
        var longAgo = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_dir.File(ConfigFile), longAgo);

        Service().Apply(Output, Mic);

        Assert.Equal(longAgo, File.GetLastWriteTimeUtc(_dir.File(ConfigFile)));
        Assert.Equal([ConfigFile, EqFile], Files()); // nothing was changed, so there is no backup
    }

    [Fact]
    public void Readonly_config_dir_does_not_throw()
    {
        // A folder with the name of the file: as in a read-only folder, the file cannot be written.
        Directory.CreateDirectory(_dir.File(EqFile));

        var service = Service();
        service.Apply(Output, Mic);

        Assert.NotNull(service.LastError);
        Assert.Contains(service.LastError, Assert.Single(_log));
        Assert.Equal([EqFile], Files());

        Directory.Delete(_dir.File(EqFile));
        service.Apply(Output, Mic);

        Assert.Null(service.LastError);
        Assert.Equal(EqConfigWriter.Build(Output, Mic), Read(EqFile));
    }

    [Fact]
    public void Missing_config_dir_is_an_error_and_not_created()
    {
        Directory.Delete(_dir.Path);

        var service = Service();
        service.Apply(Output, Mic);

        Assert.NotNull(service.LastError);
        Assert.False(Directory.Exists(_dir.Path));
    }

    [Fact]
    public void Config_txt_is_not_changed_when_the_backup_fails()
    {
        WriteConfig(Fixture);
        Directory.CreateDirectory(_dir.File(BackupFile + ".mmx200-tmp"));

        var service = Service();
        service.Apply(Output, Mic);

        Assert.NotNull(service.LastError);
        Assert.Equal(Fixture, File.ReadAllBytes(_dir.File(ConfigFile)));
    }

    // Equalizer APO reads its files right after every change, and they cannot be replaced meanwhile.
    [Fact]
    public void Waits_for_a_reader_to_finish()
    {
        var service = Service();
        _dir.Write(EqFile, "old");
        using var reader = OpenReader(EqFile);
        BeforeMoveOf(EqFile, service, attempt =>
        {
            if (attempt == 2)
                reader.Dispose();
        });

        service.Apply(Output, Mic);

        Assert.Null(service.LastError);
        Assert.Equal(EqConfigWriter.Build(Output, Mic), Read(EqFile));
    }

    [Fact]
    public void Foreign_save_between_read_and_replace_survives()
    {
        WriteConfig("Preamp: -1 dB\r\n"u8);
        var service = Service();
        BeforeMoveOf(ConfigFile, service, attempt =>
        {
            if (attempt == 1)
                WriteConfig("Preamp: -1 dB\r\nFilter 1: ON PK Fc 100 Hz Gain 3 dB Q 1"u8);
        });

        service.Apply(Output, Mic);

        Assert.Equal(Include + "\r\nPreamp: -1 dB\r\nFilter 1: ON PK Fc 100 Hz Gain 3 dB Q 1", Read(ConfigFile));
        Assert.Equal("Preamp: -1 dB\r\n", Read(BackupFile)); // the first original
        Assert.Equal([ConfigFile, BackupFile, EqFile], Files());
        Assert.Null(service.LastError);
    }

    [Fact]
    public void Foreign_save_while_waiting_for_a_reader_survives()
    {
        WriteConfig("Preamp: -1 dB\r\n"u8);
        var service = Service();
        using var reader = OpenReader(ConfigFile);
        BeforeMoveOf(ConfigFile, service, attempt =>
        {
            if (attempt == 2)
            {
                reader.Dispose();
                WriteConfig("Preamp: -9 dB\r\n"u8);
            }
        });

        service.Apply(Output, Mic);

        Assert.Equal(Include + "\r\nPreamp: -9 dB\r\n", Read(ConfigFile));
        Assert.Null(service.LastError);
    }

    [Fact]
    public void Foreign_save_that_has_our_include_already_is_not_rewritten()
    {
        var longAgo = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        WriteConfig("Preamp: -1 dB\r\n"u8);
        var service = Service();
        BeforeMoveOf(ConfigFile, service, _ =>
        {
            WriteConfig("Include: mmx200-companion.txt\r\nPreamp: -9 dB\r\n"u8);
            File.SetLastWriteTimeUtc(_dir.File(ConfigFile), longAgo);
        });

        service.Apply(Output, Mic);

        Assert.Equal(Include + "\r\nPreamp: -9 dB\r\n", Read(ConfigFile));
        Assert.Equal(longAgo, File.GetLastWriteTimeUtc(_dir.File(ConfigFile)));
        Assert.Equal([ConfigFile, BackupFile, EqFile], Files());
        Assert.Null(service.LastError);
    }

    [Fact]
    public void Config_txt_that_appears_meanwhile_is_not_overwritten()
    {
        var service = Service();
        BeforeMoveOf(ConfigFile, service, attempt =>
        {
            if (attempt == 1)
                WriteConfig("Preamp: -9 dB\r\n"u8);
        });

        service.Apply(Output, Mic);

        Assert.Equal(Include + "\r\nPreamp: -9 dB\r\n", Read(ConfigFile));
        Assert.Equal("Preamp: -9 dB\r\n", Read(BackupFile));
        Assert.Null(service.LastError);
    }

    [Fact]
    public void Config_txt_that_keeps_changing_is_left_alone()
    {
        WriteConfig("Preamp: -1 dB\r\n"u8);
        var service = Service();
        var latest = "";
        BeforeMoveOf(ConfigFile, service, attempt =>
        {
            latest = $"Preamp: -{attempt} dB\n";
            WriteConfig(Encoding.ASCII.GetBytes(latest));
        });

        service.Apply(Output, Mic);

        Assert.Equal(latest, Read(ConfigFile));
        Assert.Equal([ConfigFile, BackupFile, EqFile], Files());
        Assert.NotNull(service.LastError);
        Assert.Single(_log);
    }

    [Fact]
    public void Temporary_files_of_others_are_left_untouched()
    {
        string[] foreign = [ConfigFile + ".tmp", EqFile + ".tmp", BackupFile + ".tmp"];
        foreach (var name in foreign)
            _dir.Write(name, "foreign");
        WriteConfig(Fixture);

        var service = Service();
        service.Apply(Output, Mic);

        Assert.All(foreign, name => Assert.Equal("foreign", Read(name)));
        Assert.Equal(foreign.Length + 3, Files().Length);
        Assert.Null(service.LastError);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Factory_lines_enabled_again_by_the_user_stay_enabled(bool includeIsFirst)
    {
        var include = Encoding.ASCII.GetBytes(Include);
        byte[] withIncludeFirst = [.. include, .. "\r\n"u8, .. Fixture];
        WriteConfig(includeIsFirst ? withIncludeFirst : [.. Fixture, .. "\r\n"u8, .. include]);

        Service().Apply(Output, Mic);

        Assert.Equal(withIncludeFirst, File.ReadAllBytes(_dir.File(ConfigFile)));
    }

    [Fact]
    public void Factory_lines_are_disabled_when_only_a_commented_include_is_present()
    {
        WriteConfig([.. "# Include: mmx200-companion.txt\r\n"u8, .. Fixture]);

        Service().Apply(Output, Mic);

        Assert.All(Read(ConfigFile).Split("\r\n")[1..], line => Assert.StartsWith("# ", line));
    }

    [Fact]
    public void Other_entries_are_noticed_when_applying()
    {
        WriteConfig("Preamp: -1 dB\r\n"u8);
        var service = new EqualizerService(_locator);
        Assert.False(service.HasOtherEntries);

        service.Refresh(OutputGuid, MicGuid);
        Assert.True(service.HasOtherEntries);

        service.Apply(Output, Mic);
        Assert.True(service.HasOtherEntries);

        WriteConfig("# Preamp: -1 dB\r\n"u8);
        service.Apply(Output, Mic);
        Assert.False(service.HasOtherEntries);
    }

    [Fact]
    public void Other_entries_added_or_removed_later_are_noticed_with_the_next_refresh()
    {
        var service = Service();
        service.Apply(Output, Mic);
        Assert.False(service.HasOtherEntries);

        WriteConfig("Include: mmx200-companion.txt\r\nPreamp: -1 dB\r\n"u8);
        service.Refresh(OutputGuid, MicGuid);
        Assert.True(service.HasOtherEntries);

        File.Delete(_dir.File(ConfigFile));
        service.Refresh(OutputGuid, MicGuid);
        Assert.False(service.HasOtherEntries);
    }

    // They are about to be commented out.
    [Fact]
    public void Factory_config_has_no_other_entries_neither_before_nor_after_the_setup()
    {
        WriteConfig(Fixture);

        var service = Service();
        Assert.False(service.HasOtherEntries);

        service.Apply(Output, Mic);
        Assert.False(service.HasOtherEntries);
    }

    [Fact]
    public void Without_installation_there_are_no_other_entries()
    {
        WriteConfig("Preamp: -1 dB\r\n"u8);
        var service = Service();
        Assert.True(service.HasOtherEntries);

        _locator.Status = new(false, _dir.Path, false, false);
        service.Refresh(OutputGuid, MicGuid);

        Assert.False(service.HasOtherEntries);
    }

    // As while another program is saving it.
    [Fact]
    public void Config_txt_that_cannot_be_read_changes_nothing_about_the_other_entries()
    {
        WriteConfig("Preamp: -1 dB\r\n"u8);
        var service = Service();

        using (File.Open(_dir.File(ConfigFile), FileMode.Open, FileAccess.Read, FileShare.None))
            service.Refresh(OutputGuid, MicGuid);

        Assert.True(service.HasOtherEntries);
        Assert.Contains(ConfigFile, Assert.Single(_log));
        Assert.Null(service.LastError);
    }

    private EqualizerService Service()
    {
        var service = new EqualizerService(_locator, _log.Add);
        service.Refresh(OutputGuid, MicGuid);
        return service;
    }

    /// <summary>Has the action called before every attempt to replace this file, with its number.</summary>
    private void BeforeMoveOf(string name, EqualizerService service, Action<int> action)
    {
        var attempt = 0;
        service.BeforeMove = path =>
        {
            if (path == _dir.File(name))
                action(++attempt);
        };
    }

    // As Equalizer APO opens its files.
    private FileStream OpenReader(string name) =>
        File.Open(_dir.File(name), FileMode.Open, FileAccess.Read, FileShare.Read);

    private void WriteConfig(ReadOnlySpan<byte> content) => File.WriteAllBytes(_dir.File(ConfigFile), content);

    private string Read(string name) => File.ReadAllText(_dir.File(name));

    // The names of everything in the folder, including temporary files left behind.
    private string[] Files() =>
        [.. Directory.GetFileSystemEntries(_dir.Path).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];
}
