namespace Mmx200Companion.Core.Equalizer;

/// <summary>What is known about Equalizer APO on this computer.</summary>
/// <param name="Installed">Whether it is installed and its config folder is known.</param>
/// <param name="ConfigDir">The folder of its "config.txt"; null if it is not installed.</param>
/// <param name="OutputEnabled">Whether it is enabled for the output of the dongle.</param>
/// <param name="MicEnabled">Whether it is enabled for the microphone of the dongle.</param>
public sealed record ApoStatus(bool Installed, string? ConfigDir, bool OutputEnabled, bool MicEnabled)
{
    public static readonly ApoStatus NotInstalled = new(false, null, false, false);
}

/// <summary>Finds the installation of Equalizer APO.</summary>
public interface IApoLocator
{
    /// <summary>
    /// Looks for the installation and whether it is enabled for the two endpoints. Never throws.
    /// </summary>
    /// <param name="outputGuid">The output endpoint in braces; null if there is none.</param>
    /// <param name="micGuid">The microphone endpoint in braces; null if there is none.</param>
    ApoStatus Detect(string? outputGuid, string? micGuid);
}
