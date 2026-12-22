using System.Globalization;
using Mmx200Companion.Core.Logging;

namespace Mmx200Companion.Core.Tests;

public class LogFilesTests
{
    [Fact]
    public void There_is_one_file_per_day() =>
        Assert.Equal("2026-02-03.log", LogFiles.NameFor(new DateOnly(2026, 2, 3)));

    [Fact]
    public void Line_starts_with_an_ISO_timestamp()
    {
        var time = new DateTimeOffset(2026, 2, 3, 4, 5, 6, 78, TimeSpan.FromHours(1));

        Assert.Equal("2026-02-03T04:05:06.078+01:00 dongle removed", LogFiles.Line(time, "dongle removed"));
    }

    [Fact]
    public void Further_lines_of_a_message_are_indented()
    {
        var line = LogFiles.Line(DateTimeOffset.UnixEpoch, "failed\r\n   at A\n   at B");

        Assert.Equal(
            ["1970-01-01T00:00:00.000+00:00 failed", "       at A", "       at B"],
            line.Split(Environment.NewLine));
    }

    [Fact]
    public void Names_and_lines_do_not_depend_on_the_culture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            // Another calendar and another time separator.
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            Assert.Equal("2026-02-03.log", LogFiles.NameFor(new DateOnly(2026, 2, 3)));

            CultureInfo.CurrentCulture = new CultureInfo("fi-FI");
            Assert.StartsWith("1970-01-01T00:00:00.000+00:00 ", LogFiles.Line(DateTimeOffset.UnixEpoch, ""));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void The_seven_newest_files_are_kept()
    {
        string[] names =
        [
            "2026-01-02.log", "2025-12-31.log", "2026-01-05.log", "2025-12-30.log", "2026-01-01.log",
            "2026-01-04.log", "2026-01-06.log", "2026-01-03.log", "2025-02-01.log",
        ];

        Assert.Equal(["2025-02-01.log", "2025-12-30.log"], LogFiles.ToDelete(names).Order());
    }

    [Fact]
    public void Up_to_seven_files_are_all_kept() =>
        Assert.Empty(LogFiles.ToDelete(Enumerable.Range(1, 7).Select(day => $"2026-01-0{day}.log")));

    [Fact]
    public void Files_that_are_not_ours_are_neither_counted_nor_deleted()
    {
        string[] foreign = ["notes.log", "2020-01-01.txt", "2020-13-01.log", "2020-1-1.log", "2020-01-01 (2).log"];
        var ours = Enumerable.Range(1, 8).Select(day => $"2026-01-0{day}.log");

        Assert.Equal(["2026-01-01.log"], LogFiles.ToDelete([.. foreign, .. ours]));
    }
}
