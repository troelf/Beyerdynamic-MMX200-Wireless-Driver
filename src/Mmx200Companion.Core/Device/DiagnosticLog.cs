using System.Globalization;
using System.Text;

namespace Mmx200Companion.Core.Device;

/// <summary>One entry of the diagnostic log: either an input report or a note of the user.</summary>
/// <param name="Time">When the report was first read, or the time of the note.</param>
/// <param name="Channel">The collection the report came from; null for a note.</param>
/// <param name="Data">The bytes of the report; null for a note.</param>
/// <param name="Note">The text of the note; null for a report.</param>
/// <param name="Count">How many identical reports in a row the entry stands for; 1 for a note.</param>
public sealed record DiagnosticEntry(DateTimeOffset Time, HidChannel? Channel, byte[]? Data, string? Note, int Count);

/// <summary>
/// Records the input reports of the dongle and notes of the user, for a later analysis of the
/// protocol. Identical reports in a row are counted instead of repeated, and only the newest
/// <see cref="MaxEntries"/> entries are kept. Thread-safe.
/// </summary>
public sealed class DiagnosticLog
{
    public const int MaxEntries = 5000;

    private readonly Lock _lock = new();
    private readonly List<DiagnosticEntry> _entries = [];

    /// <summary>A snapshot of the entries, oldest first.</summary>
    public IReadOnlyList<DiagnosticEntry> Entries
    {
        get
        {
            lock (_lock)
                return [.. _entries];
        }
    }

    /// <summary>Raised after every change, on the thread that made it.</summary>
    public event Action? Changed;

    public void Add(HidReport report)
    {
        lock (_lock)
        {
            var last = _entries.Count > 0 ? _entries[^1] : null;

            // A note has no channel, so the report after a note always starts a new entry.
            if (last?.Channel == report.Channel && last.Data.AsSpan().SequenceEqual(report.Data))
                _entries[^1] = last with { Count = last.Count + 1 };
            else
                Append(new DiagnosticEntry(report.Time, report.Channel, report.Data, null, 1));
        }

        Changed?.Invoke();
    }

    /// <summary>Adds a note of the user. Blank text is ignored.</summary>
    public void AddNote(string text, DateTimeOffset time)
    {
        // The export has one line per entry.
        var note = text.ReplaceLineEndings(" ").Trim();
        if (note.Length == 0)
            return;

        lock (_lock)
            Append(new DiagnosticEntry(time, null, null, note, 1));

        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_lock)
            _entries.Clear();

        Changed?.Invoke();
    }

    /// <summary>The log as text: a header line, then one line per entry, each ending in CRLF.</summary>
    public string ExportText()
    {
        var text = new StringBuilder("MMX 200 Companion diagnostic log\r\n");
        foreach (var entry in Entries)
            text.Append(Line(entry)).Append("\r\n");

        return text.ToString();
    }

    // The caller holds the lock.
    private void Append(DiagnosticEntry entry)
    {
        if (_entries.Count == MaxEntries)
            _entries.RemoveAt(0);

        _entries.Add(entry);
    }

    private static string Line(DiagnosticEntry entry)
    {
        var time = entry.Time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        if (entry is not { Channel: { } channel, Data: { } data })
            return $"{time}  NOTE  {entry.Note}";

        var page = UsagePageMap.ToUsagePage(channel).ToString("X4");
        var repeats = entry.Count > 1 ? $"  x{entry.Count}" : "";
        var bytes = BitConverter.ToString(data).Replace('-', ' ');
        return $"{time}  {page}{repeats}  {bytes}";
    }
}
