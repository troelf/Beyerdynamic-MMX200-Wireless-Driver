using System.Globalization;
using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.Tests;

public class DiagnosticLogTests
{
    private const string Header = "MMX 200 Companion diagnostic log\r\n";

    // An offset hardly any machine is in, so that a conversion to local time would show.
    private static readonly DateTimeOffset Noon = new(2026, 12, 22, 12, 0, 0, TimeSpan.FromHours(5.75));

    [Fact]
    public void Identical_consecutive_reports_collapse()
    {
        var log = new DiagnosticLog();

        // Every report brings its own array, so this has to compare the bytes.
        log.Add(Report(0, [0x55, 0x6B, 0x00]));
        log.Add(Report(1, [0x55, 0x6B, 0x00]));
        log.Add(Report(2, [0x55, 0x6B, 0x00]));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(3, entry.Count);
        Assert.Equal(Noon, entry.Time);
        Assert.Equal(HidChannel.VendorStatus, entry.Channel);
        Assert.Equal(new byte[] { 0x55, 0x6B, 0x00 }, entry.Data);
        Assert.Null(entry.Note);
    }

    [Fact]
    public void Different_channel_does_not_collapse()
    {
        var log = new DiagnosticLog();

        log.Add(Report(0, [0x55, 0x6B, 0x00], HidChannel.VendorStatus));
        log.Add(Report(1, [0x55, 0x6B, 0x00], HidChannel.VendorCommand));

        Assert.Equal(2, log.Entries.Count);
        Assert.Equal(HidChannel.VendorStatus, log.Entries[0].Channel);
        Assert.Equal(HidChannel.VendorCommand, log.Entries[1].Channel);
    }

    [Theory]
    [InlineData(new byte[] { 0x55, 0x6B, 0x01 })]
    [InlineData(new byte[] { 0x55, 0x6B })]
    [InlineData(new byte[] { 0x55, 0x6B, 0x00, 0x00 })]
    public void Different_data_does_not_collapse(byte[] second)
    {
        var log = new DiagnosticLog();

        log.Add(Report(0, [0x55, 0x6B, 0x00]));
        log.Add(Report(1, second));

        Assert.Equal(2, log.Entries.Count);
    }

    [Fact]
    public void Only_reports_in_a_row_collapse()
    {
        var log = new DiagnosticLog();

        log.Add(Report(0, [0x55, 0x6B, 0x00]));
        log.Add(Report(1, [0x55, 0x6B, 0x01]));
        log.Add(Report(2, [0x55, 0x6B, 0x00]));

        Assert.Equal(3, log.Entries.Count);
    }

    [Fact]
    public void Note_breaks_collapsing()
    {
        var log = new DiagnosticLog();

        log.Add(Report(0, [0x55, 0x6B, 0x00]));
        log.AddNote("Headset aus", At(1));
        log.Add(Report(2, [0x55, 0x6B, 0x00]));

        Assert.Equal(3, log.Entries.Count);
        Assert.All(log.Entries, entry => Assert.Equal(1, entry.Count));
        var note = log.Entries[1];
        Assert.Equal("Headset aus", note.Note);
        Assert.Equal(At(1), note.Time);
        Assert.Null(note.Channel);
        Assert.Null(note.Data);
    }

    [Fact]
    public void Oldest_entries_dropped_beyond_max()
    {
        var log = new DiagnosticLog();

        for (var i = 0; i <= 5000; i++)
            log.Add(Report(0, Numbered(i)));

        Assert.Equal(5000, DiagnosticLog.MaxEntries);
        Assert.Equal(5000, log.Entries.Count);
        Assert.Equal(Numbered(1), log.Entries[0].Data);
        Assert.Equal(Numbered(5000), log.Entries[^1].Data);
    }

    [Fact]
    public void Notes_count_towards_max()
    {
        var log = new DiagnosticLog();
        for (var i = 0; i < DiagnosticLog.MaxEntries; i++)
            log.Add(Report(0, Numbered(i)));

        log.AddNote("voll", At(1));

        Assert.Equal(DiagnosticLog.MaxEntries, log.Entries.Count);
        Assert.Equal(Numbered(1), log.Entries[0].Data);
        Assert.Equal("voll", log.Entries[^1].Note);
    }

    [Fact]
    public void Export_of_empty_log_is_the_header_line()
    {
        Assert.Equal(Header, new DiagnosticLog().ExportText());
    }

    [Fact]
    public void Export_formats_report_line()
    {
        var log = new DiagnosticLog();
        log.Add(Report(0, [0x55, 0x6B, 0x00]));
        log.Add(Report(1, [0x55, 0x6B, 0x00]));

        Assert.Equal(Header + "12:00:00.000  FF90  x2  55 6B 00\r\n", log.ExportText());
    }

    [Theory]
    [InlineData(HidChannel.VendorCommand, "FF99")]
    [InlineData(HidChannel.VendorStatus, "FF90")]
    [InlineData(HidChannel.Consumer, "000C")]
    [InlineData(HidChannel.Telephony, "000B")]
    public void Export_omits_the_count_of_a_single_report(HidChannel channel, string page)
    {
        var log = new DiagnosticLog();
        log.Add(Report(0, [0x0A, 0xFF], channel));

        Assert.Equal(Header + $"12:00:00.000  {page}  0A FF\r\n", log.ExportText());
    }

    [Fact]
    public void Export_formats_note_line()
    {
        var log = new DiagnosticLog();
        log.AddNote("Akku lädt", At(1));

        Assert.Equal(Header + "12:00:01.000  NOTE  Akku lädt\r\n", log.ExportText());
    }

    [Fact]
    public void Export_lists_entries_oldest_first_on_a_24_hour_clock()
    {
        var time = new DateTimeOffset(2026, 12, 22, 23, 5, 9, 7, TimeSpan.FromHours(-3.5));
        var log = new DiagnosticLog();
        log.AddNote("Headset an", time);
        log.Add(new HidReport(time.AddMilliseconds(120), HidChannel.Consumer, [0x01, 0x00]));

        Assert.Equal(
            Header + "23:05:09.007  NOTE  Headset an\r\n23:05:09.127  000C  01 00\r\n",
            log.ExportText());
    }

    [Fact]
    public void Export_does_not_follow_the_current_culture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.TimeSeparator = "!";
        var log = new DiagnosticLog();
        log.Add(Report(0, [0x55]));
        log.AddNote("an", At(1));
        var previous = CultureInfo.CurrentCulture;

        string text;
        try
        {
            CultureInfo.CurrentCulture = culture;
            text = log.ExportText();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Equal(Header + "12:00:00.000  FF90  55\r\n12:00:01.000  NOTE  an\r\n", text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n")]
    public void Empty_note_is_ignored(string text)
    {
        var log = new DiagnosticLog();
        var changes = 0;
        log.Changed += () => changes++;

        log.AddNote(text, Noon);

        Assert.Empty(log.Entries);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void Note_is_kept_on_one_line()
    {
        var log = new DiagnosticLog();

        log.AddNote("  Headset aus\r\nund wieder an\n", Noon);

        Assert.Equal("Headset aus und wieder an", Assert.Single(log.Entries).Note);
    }

    [Fact]
    public void Changed_is_raised_for_every_change()
    {
        var log = new DiagnosticLog();
        var changes = 0;
        log.Changed += () => changes++;

        log.Add(Report(0, [0x55]));
        log.Add(Report(1, [0x55])); // only raises the count
        log.AddNote("an", At(2));
        log.Clear();

        Assert.Equal(4, changes);
    }

    [Fact]
    public void Clear_removes_all_entries()
    {
        var log = new DiagnosticLog();
        log.Add(Report(0, [0x55]));
        log.AddNote("an", At(1));

        log.Clear();

        Assert.Empty(log.Entries);
        log.Add(Report(2, [0x55]));
        Assert.Equal(1, Assert.Single(log.Entries).Count);
    }

    [Fact]
    public void Entries_is_a_snapshot()
    {
        var log = new DiagnosticLog();
        log.Add(Report(0, [0x55]));
        var before = log.Entries;

        log.Add(Report(1, [0x55]));
        log.AddNote("an", At(2));

        Assert.Equal(1, Assert.Single(before).Count);
    }

    [Fact]
    public void Changed_is_raised_outside_the_lock()
    {
        var log = new DiagnosticLog();
        var readable = false;
        log.Changed += () =>
        {
            // Another thread can only read while the handler runs if the lock is free.
            var reader = new Thread(() => _ = log.Entries) { IsBackground = true };
            reader.Start();
            readable = reader.Join(TimeSpan.FromSeconds(5));
        };

        log.Add(Report(0, [0x55]));

        Assert.True(readable);
    }

    [Fact]
    public void Concurrent_adds_lose_nothing()
    {
        var log = new DiagnosticLog();
        var report = Report(0, [0x55]);

        // Identical reports all raise the count of the same entry, so a lost update shows.
        Parallel.For(0, 100_000, _ => log.Add(report));

        Assert.Equal(100_000, Assert.Single(log.Entries).Count);
    }

    private static DateTimeOffset At(int second) => Noon.AddSeconds(second);

    private static HidReport Report(int second, byte[] data, HidChannel channel = HidChannel.VendorStatus) =>
        new(At(second), channel, data);

    private static byte[] Numbered(int number) => [0x55, (byte)(number >> 8), (byte)number];
}
