namespace Mmx200Companion.Core.Equalizer;

/// <summary>
/// Edits the text of the "config.txt" of Equalizer APO. Lines end with LF or CRLF; a leading byte
/// order mark is not part of the first line. Active lines are those that are neither blank nor
/// commented out with "#".
/// </summary>
public static class ConfigTxtEditor
{
    /// <summary>The line that makes Equalizer APO read the file of this app.</summary>
    public const string IncludeLine = "Include: mmx200-companion.txt";

    private const string ByteOrderMark = "\uFEFF";

    // The active lines of the file that the setup of Equalizer APO installs. A copy of it is in the
    // tests: Fixtures/config-default.txt.
    private static readonly string[] FactoryLines =
    [
        "Preamp: -6 dB",
        "Include: example.txt",
        "GraphicEQ: 25 0; 40 0; 63 0; 100 0; 160 0; 250 0; 400 0; 630 0; 1000 0; 1600 0; 2500 0; 4000 0; 6300 0; 10000 0; 16000 0",
    ];

    /// <summary>
    /// Makes <see cref="IncludeLine"/> the first active line and removes all others like it, which
    /// would apply the filters again. If it already is the first active line, it stays where it is;
    /// otherwise it becomes the first line. Everything else is preserved, including the byte order
    /// mark, the line endings and a missing line ending at the end.
    /// </summary>
    public static string EnsureIncludeFirst(string content)
    {
        var (mark, lines) = Split(content);
        var firstActive = lines.FindIndex(IsActive);
        var isInPlace = firstActive >= 0 && IsInclude(lines[firstActive]);

        var kept = lines.Where((line, i) => !IsInclude(line) || (isInPlace && i == firstActive));
        var text = string.Concat(kept);

        // If the last line was removed, the one before it still has its line ending.
        if (lines.Count > 0 && !lines[^1].EndsWith('\n'))
            text = WithoutFinalLineEnding(text);

        return isInPlace
            ? mark + text
            : mark + IncludeLine + PrevailingLineEnding(lines) + text;
    }

    /// <summary>
    /// Whether the active lines, apart from <see cref="IncludeLine"/>, are exactly those that
    /// Equalizer APO comes with. Blanks around the lines do not matter.
    /// </summary>
    public static bool IsFactoryDefault(string content) =>
        Split(content).Lines
            .Where(line => IsActive(line) && !IsInclude(line))
            .Select(line => line.Trim())
            .SequenceEqual(FactoryLines);

    /// <summary>
    /// Comments out the active lines that Equalizer APO comes with. Meant for content that
    /// <see cref="IsFactoryDefault"/>.
    /// </summary>
    public static string DisableFactoryDefaults(string content)
    {
        var (mark, lines) = Split(content);
        return mark + string.Concat(lines.Select(line => FactoryLines.Contains(line.Trim()) ? "# " + line : line));
    }

    private static bool IsActive(string line)
    {
        var text = line.AsSpan().Trim();
        return !text.IsEmpty && text[0] != '#';
    }

    private static bool IsInclude(string line) =>
        line.AsSpan().Trim().Equals(IncludeLine, StringComparison.OrdinalIgnoreCase);

    /// <summary>Splits into the byte order mark, if any, and the lines with their line endings.</summary>
    private static (string Mark, List<string> Lines) Split(string content)
    {
        var mark = content.StartsWith(ByteOrderMark, StringComparison.Ordinal) ? ByteOrderMark : "";

        List<string> lines = [];
        for (var start = mark.Length; start < content.Length;)
        {
            var lineFeed = content.IndexOf('\n', start);
            var end = lineFeed < 0 ? content.Length : lineFeed + 1;
            lines.Add(content[start..end]);
            start = end;
        }

        return (mark, lines);
    }

    // CRLF if there is no line ending yet, or as many of the one as of the other.
    private static string PrevailingLineEnding(List<string> lines)
    {
        var crLf = lines.Count(line => line.EndsWith("\r\n", StringComparison.Ordinal));
        var lf = lines.Count(line => line.EndsWith('\n')) - crLf;
        return lf > crLf ? "\n" : "\r\n";
    }

    private static string WithoutFinalLineEnding(string text) =>
        text.EndsWith("\r\n", StringComparison.Ordinal) ? text[..^2]
        : text.EndsWith('\n') ? text[..^1]
        : text;
}
