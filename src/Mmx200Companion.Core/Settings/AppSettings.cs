using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Settings;

/// <summary>The settings of the app. <see cref="SettingsStore"/> keeps them within their ranges.</summary>
public sealed record AppSettings
{
    public bool StartWithWindows { get; init; } = true;
    public bool VolumeGuardEnabled { get; init; } = false;
    public int VolumeGuardPercent { get; init; } = 50;       // 5…100
    public bool TrustLinkReport { get; init; } = false;
    public EqSelection OutputEq { get; init; } = new(false, "Neutral");
    public EqSelection MicEq { get; init; } = new(false, "Neutral");
    public double SidetoneLevel { get; init; } = 0.3;         // 0…1
    public bool SidetoneNoticeShown { get; init; } = false;

    /// <summary>
    /// The output endpoint of the dongle that was there last, in braces; null if there never was one.
    /// The equalizer keeps working for it while the dongle is unplugged.
    /// </summary>
    public string? LastOutputEndpointGuid { get; init; }

    /// <summary>The same for the microphone.</summary>
    public string? LastMicEndpointGuid { get; init; }
}
