using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Settings;

/// <summary>
/// Keeps the settings in "settings.json". Values out of range are corrected on the way in and out.
/// </summary>
/// <param name="dir">The folder of the file; created on the first save.</param>
/// <param name="log">Receives a message for every problem with the file.</param>
public sealed class SettingsStore(string dir, Action<string>? log = null)
{
    private static readonly AppSettings Defaults = new();

    private readonly JsonFile<AppSettings> _file = new(dir, "settings.json", log);

    // There is a file whose content is not in the settings that Load() returned.
    private bool _isFileUnread;

    /// <summary>What came of the last <see cref="Load"/>; null before the first one.</summary>
    public LoadResult? LastLoad { get; private set; }

    /// <summary>The stored settings; the defaults if there are none or they cannot be read.</summary>
    public AppSettings Load()
    {
        LastLoad = _file.Read(out var settings);
        _isFileUnread = LastLoad == LoadResult.Unreadable;
        return Corrected(settings ?? Defaults);
    }

    /// <summary>
    /// Replaces the stored settings. If they could not be read before, the file is copied to
    /// "settings.json.bad" first; nothing is saved as long as that fails.
    /// </summary>
    public void Save(AppSettings s)
    {
        if (_isFileUnread && !_file.TryCopyAside())
            return;

        _isFileUnread = false;
        _file.Write(Corrected(s));
    }

    /// <summary>The settings as they would be saved: with all values within their ranges.</summary>
    internal static AppSettings Corrected(AppSettings s) => s with
    {
        VolumeGuardPercent = Math.Clamp(s.VolumeGuardPercent, 5, 100),
        SidetoneLevel = double.IsFinite(s.SidetoneLevel)
            ? Math.Clamp(s.SidetoneLevel, 0, 1)
            : Defaults.SidetoneLevel,
        OutputEq = Corrected(s.OutputEq),
        MicEq = Corrected(s.MicEq),
        LastOutputEndpointGuid = CorrectedGuid(s.LastOutputEndpointGuid),
        LastMicEndpointGuid = CorrectedGuid(s.LastMicEndpointGuid),
    };

    private static string? CorrectedGuid(string? guid) =>
        Guid.TryParseExact(guid, "B", out var parsed) ? parsed.ToString("B") : null;

    // The file may hold null where the type does not allow it.
    private static EqSelection Corrected(EqSelection? selection)
    {
        if (selection is null)
            return new(false, "Neutral");

        return string.IsNullOrWhiteSpace(selection.ProfileName)
            ? selection with { ProfileName = "Neutral" }
            : selection;
    }
}
