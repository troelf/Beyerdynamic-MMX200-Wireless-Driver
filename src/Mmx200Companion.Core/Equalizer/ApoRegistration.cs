using System.Diagnostics.CodeAnalysis;

namespace Mmx200Companion.Core.Equalizer;

/// <summary>
/// Recognizes whether Equalizer APO is installed and whether it is enabled for an audio endpoint.
/// </summary>
/// <remarks>
/// <para>
/// Windows keeps the audio effects of an endpoint as class ids in values of its registry key
/// "FxProperties". When Equalizer APO is enabled for an endpoint, it writes its own class ids there:
/// that of its first stage (pre-mix) as LFX or SFX, and for outputs that of its second stage
/// (post-mix) as GFX, MFX or EFX. Which of them are used depends on the driver and on the options
/// chosen by the user. It considers itself enabled if any of these values has one of its class ids,
/// and so does this class.
/// </para>
/// <para>
/// Taken from the source of Equalizer APO, at commit 53d885f7 of
/// https://github.com/mirror/equalizerapo (Subversion trunk r100, after version 1.4):
/// DeviceAPOInfo.cpp, lines 53-62 (value names), 273-297 (detection, in load) and 555-609 (what
/// install writes); helpers/RegistryHelper.h, lines 29 and 31 (class ids). Not yet compared with a
/// real installation.
/// </para>
/// </remarks>
public static class ApoRegistration
{
    private static readonly Guid PreMix = new("eacd2258-fcac-4ff4-b36d-419e924a6d79");
    private static readonly Guid PostMix = new("ec1cc9ce-faed-4822-828a-82a81a6f018f");

    private static readonly string[] EffectValueNames =
    [
        "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},1", // LFX
        "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},2", // GFX
        "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},5", // SFX
        "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},6", // MFX
        "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},7", // EFX
    ];

    /// <summary>
    /// Whether Equalizer APO is installed. The registry alone does not tell: its uninstaller leaves
    /// the config path behind (Setup/Setup.nsi, line 353). It also leaves the folder unless the user
    /// chooses to remove the configurations (lines 294-300); then this is still true.
    /// </summary>
    /// <param name="configPath">The config path in the registry; null if there is none.</param>
    /// <param name="directoryExists">Tells whether a folder exists.</param>
    public static bool IsInstalled([NotNullWhen(true)] string? configPath, Func<string, bool> directoryExists) =>
        !string.IsNullOrWhiteSpace(configPath) && directoryExists(configPath);

    /// <summary>Whether Equalizer APO is enabled for the endpoint with these values.</summary>
    /// <param name="readFxValue">
    /// Returns the text of a value in the "FxProperties" of the endpoint, by its name; null if there
    /// is none.
    /// </param>
    public static bool IsEnabled(Func<string, string?> readFxValue) =>
        EffectValueNames.Any(name =>
            Guid.TryParse(readFxValue(name), out var classId) && (classId == PreMix || classId == PostMix));
}
