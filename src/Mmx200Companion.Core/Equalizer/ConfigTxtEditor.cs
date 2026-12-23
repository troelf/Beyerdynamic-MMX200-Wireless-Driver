namespace Mmx200Companion.Core.Equalizer;

/// <summary>
/// Edits the text of the "config.txt" of Equalizer APO. Lines end with LF or CRLF. Active lines are
/// those that are neither blank nor commented out with "#".
/// </summary>
/// <remarks>
/// Line numbers in the comments refer to the source of Equalizer APO named in
/// <see cref="ApoRegistration"/>.
/// </remarks>
public static class ConfigTxtEditor
{
    /// <summary>The line that makes Equalizer APO read the file of this app.</summary>
    public const string IncludeLine = IncludeCommand + ": " + EqualizerService.FileName;

    private const string IncludeCommand = "Include";

    private const string ByteOrderMark = "\uFEFF";

    // Takes the byte order mark, see EnsureIncludeFirst.
    private const string CommentLine = "# MMX 200 Companion";

    // What the C function iswspace accepts, as far as it is ASCII and can be within a line.
    private const string Blanks = " \t\v\f\r";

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
    /// <remarks>
    /// Equalizer APO takes a byte order mark for a part of the first line and therefore does not
    /// recognize the command in it (FilterEngine.cpp, lines 311-329). So the line with the mark has
    /// to be a comment or empty. If it is not, a comment is inserted that takes over the mark. The
    /// include then follows as the second line.
    /// </remarks>
    public static string EnsureIncludeFirst(string content)
    {
        var (mark, lines) = Split(content);
        var lineEnding = PrevailingLineEnding(lines);
        var lacksFinalLineEnding = lines.Count > 0 && !lines[^1].EndsWith('\n');

        if (mark.Length > 0)
        {
            if (lines.Count == 0)
                lines.Add(lineEnding);
            else if (!IsBlankOrComment(lines[0]))
                lines.Insert(0, CommentLine + lineEnding);
            else if (!lines[0].EndsWith('\n'))
                lines[0] += lineEnding;
        }

        var firstActive = lines.FindIndex(IsActive);
        var isInPlace = firstActive >= 0 && IsInclude(lines[firstActive]);

        var kept = lines.Where((line, i) => !IsInclude(line) || (isInPlace && i == firstActive)).ToList();
        if (!isInPlace)
            kept.Insert(mark.Length > 0 ? 1 : 0, IncludeLine + lineEnding);

        // The last line may be another one now, which has a line ending.
        var text = string.Concat(kept);
        return mark + (lacksFinalLineEnding ? WithoutFinalLineEnding(text) : text);
    }

    /// <summary>Whether <see cref="IncludeLine"/> is there, no matter where.</summary>
    public static bool HasInclude(string content) => Split(content).Lines.Exists(line => IsInclude(line));

    /// <summary>
    /// Whether there are active lines apart from <see cref="IncludeLine"/>, which can change the sound
    /// as well.
    /// </summary>
    public static bool HasOtherEntries(string content) =>
        Split(content).Lines.Exists(line => IsActive(line) && !IsInclude(line));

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

    private static bool IsBlankOrComment(string line)
    {
        var text = line.AsSpan().Trim();
        return text.IsEmpty || text[0] == '#';
    }

    // Our include with the command in another case has no effect, so it does not count either.
    private static bool IsActive(string line) =>
        !IsBlankOrComment(line)
        && (IsInclude(line) || !IsInclude(line, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether Equalizer APO includes our file because of this line. It takes what is before the first
    /// colon as the command, without the blanks around it (FilterEngine.cpp, lines 315-329), and
    /// compares it case-sensitively (IncludeFilterFactory.cpp, line 53). It removes the blanks before
    /// the file name (lines 56-57); Windows ignores spaces after it, but no other blanks, and the case.
    /// </summary>
    private static bool IsInclude(string line, StringComparison commandComparison = StringComparison.Ordinal)
    {
        var text = WithoutFinalLineEnding(line).AsSpan();
        var colon = text.IndexOf(':');
        return colon >= 0
            && text[..colon].Trim(Blanks).Equals(IncludeCommand, commandComparison)
            && text[(colon + 1)..].TrimStart(Blanks).TrimEnd(' ')
                .Equals(EqualizerService.FileName, StringComparison.OrdinalIgnoreCase);
    }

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
