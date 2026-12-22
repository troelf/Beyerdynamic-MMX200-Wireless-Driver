namespace Mmx200Companion.Core.Equalizer;

/// <summary>A profile of the ten band equalizer.</summary>
/// <param name="Name">The name shown to the user, unique per target.</param>
/// <param name="PreampDb">The gain applied before the bands.</param>
/// <param name="GainsDb">One gain per entry of <see cref="BandsHz"/>.</param>
public sealed record EqProfile(string Name, double PreampDb, IReadOnlyList<double> GainsDb)
{
    /// <summary>The center frequencies of the bands.</summary>
    public static readonly int[] BandsHz = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    public const double MaxGainDb = 12, MinPreampDb = -24, MaxPreampDb = 12;

    /// <summary>
    /// A copy with a trimmed name and exactly one gain per band (missing ones are 0 dB), all values
    /// within their limits. What is not a finite number becomes 0 dB.
    /// </summary>
    public EqProfile Normalized()
    {
        IReadOnlyList<double> gains =
            [.. BandsHz.Select((_, band) => Limit(GainsDb.ElementAtOrDefault(band), -MaxGainDb, MaxGainDb))];

        return new(Name.Trim(), Limit(PreampDb, MinPreampDb, MaxPreampDb), gains);
    }

    private static double Limit(double value, double min, double max) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : 0;
}

/// <summary>The audio path an equalizer works on.</summary>
public enum EqTarget { Output, Mic }

/// <summary>Whether the equalizer of a target is on, and with which profile.</summary>
public sealed record EqSelection(bool Enabled, string ProfileName);
