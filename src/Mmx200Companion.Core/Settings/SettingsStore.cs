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

    /// <summary>The stored settings; the defaults if there are none or they cannot be read.</summary>
    public AppSettings Load()
    {
        _file.TryRead(out var settings);
        return Corrected(settings ?? Defaults);
    }

    public void Save(AppSettings s) => _file.Write(Corrected(s));

    private static AppSettings Corrected(AppSettings s) => s with
    {
        VolumeGuardPercent = Math.Clamp(s.VolumeGuardPercent, 5, 100),
        SidetoneLevel = double.IsFinite(s.SidetoneLevel)
            ? Math.Clamp(s.SidetoneLevel, 0, 1)
            : Defaults.SidetoneLevel,
        OutputEq = Corrected(s.OutputEq),
        MicEq = Corrected(s.MicEq),
    };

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
