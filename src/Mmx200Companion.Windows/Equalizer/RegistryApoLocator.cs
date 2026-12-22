using System.Security;
using Microsoft.Win32;
using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Windows.Equalizer;

/// <summary>Finds Equalizer APO in the registry, which is only read.</summary>
/// <param name="log">Receives a message for every problem with the registry.</param>
public sealed class RegistryApoLocator(Action<string>? log = null) : IApoLocator
{
    // Written by the setup of Equalizer APO: Setup/Setup.nsi, lines 25 and 235-243, in the source
    // named in ApoRegistration.
    private const string ApoKey = @"SOFTWARE\EqualizerAPO";
    private const string ConfigPathValue = "ConfigPath";

    private const string EndpointsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio";

    /// <inheritdoc/>
    public ApoStatus Detect(string? outputGuid, string? micGuid)
    {
        var configDir = ReadValue(ApoKey, ConfigPathValue);
        return ApoRegistration.IsInstalled(configDir, Directory.Exists)
            ? new(true, configDir, IsEnabled("Render", outputGuid), IsEnabled("Capture", micGuid))
            : ApoStatus.NotInstalled;
    }

    private bool IsEnabled(string direction, string? endpointGuid) =>
        !string.IsNullOrWhiteSpace(endpointGuid)
        && ApoRegistration.IsEnabled(name => ReadValue($@"{EndpointsKey}\{direction}\{endpointGuid}\FxProperties", name));

    /// <summary>Returns null if there is no such text or it cannot be read.</summary>
    private string? ReadValue(string key, string name)
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var opened = machine.OpenSubKey(key);
            return opened?.GetValue(name) as string;
        }
        catch (Exception e) when (e is IOException or SecurityException or UnauthorizedAccessException)
        {
            log?.Invoke($@"Cannot read {name} in HKLM\{key}: {e.Message}");
            return null;
        }
    }
}
