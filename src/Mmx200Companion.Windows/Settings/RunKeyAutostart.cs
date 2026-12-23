using System.Security;
using Microsoft.Win32;
using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Windows.Settings;

/// <summary>Has Windows start the app by a value in the "Run" key of the user.</summary>
/// <param name="exePath">The full path of the app.</param>
/// <param name="log">Receives a message for every problem with the registry.</param>
public sealed class RunKeyAutostart(string exePath, Action<string>? log = null) : IAutostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Mmx200Companion";

    public bool IsManaged => true;

    /// <summary>
    /// Whether Windows starts this very file. A value that starts a copy somewhere else does not
    /// count, so that the app replaces it after it has been moved.
    /// </summary>
    public bool Enabled
    {
        get
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey);
                return AutostartCommand.Starts(run?.GetValue(ValueName) as string, exePath);
            }
            catch (Exception e) when (IsRegistryError(e))
            {
                log?.Invoke($"Cannot read the autostart setting of Windows: {e.Message}");
                return false;
            }
        }

        set
        {
            try
            {
                using var run = Registry.CurrentUser.CreateSubKey(RunKey);
                if (value)
                    run.SetValue(ValueName, AutostartCommand.For(exePath));
                else
                    run.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            catch (Exception e) when (IsRegistryError(e))
            {
                log?.Invoke($"Cannot change the autostart setting of Windows: {e.Message}");
            }
        }
    }

    private static bool IsRegistryError(Exception e) =>
        e is IOException or SecurityException or UnauthorizedAccessException;
}
