using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Audio;

/// <summary>Protects the ears from a volume that is set too high.</summary>
public static class VolumeGuard
{
    // Keeps a level that is at the limit, except for rounding, from being lowered again.
    private const float Tolerance = 0.005f;

    /// <summary>
    /// Lowers the output to the limit in the settings if it is above. Returns true if it did.
    /// </summary>
    public static bool Apply(IVolumeControl? output, AppSettings settings)
    {
        if (output is null || !settings.VolumeGuardEnabled)
            return false;

        var limit = settings.VolumeGuardPercent / 100f;
        if (output.Level <= limit + Tolerance)
            return false;

        output.Level = limit;
        return true;
    }
}
