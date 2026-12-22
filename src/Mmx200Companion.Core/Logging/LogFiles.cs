using System.Globalization;

namespace Mmx200Companion.Core.Logging;

/// <summary>What the log files are called, what their lines look like and how long they are kept.</summary>
public static class LogFiles
{
    /// <summary>How many files are kept, including that of today.</summary>
    public const int MaxFiles = 7;

    private const string Extension = ".log";
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>The file for the messages of this day.</summary>
    public static string NameFor(DateOnly day) => day.ToString(DayFormat, CultureInfo.InvariantCulture) + Extension;

    /// <summary>
    /// The message with its time in front, without a line break at the end. Further lines of the
    /// message are indented, so that every line without indentation starts a new message.
    /// </summary>
    public static string Line(DateTimeOffset time, string message) =>
        time.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture)
        + " "
        + message.TrimEnd().ReplaceLineEndings(Environment.NewLine + "    ");

    /// <summary>
    /// Which of these files are too old to be kept. Files that are not named like one of ours are
    /// left alone.
    /// </summary>
    public static IReadOnlyList<string> ToDelete(IEnumerable<string> names) =>
    [
        .. names
            .Where(name => DayOf(name) is not null)
            .OrderByDescending(DayOf)
            .Skip(MaxFiles),
    ];

    private static DateOnly? DayOf(string name) =>
        name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)
        && DateOnly.TryParseExact(
            name[..^Extension.Length], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;
}
