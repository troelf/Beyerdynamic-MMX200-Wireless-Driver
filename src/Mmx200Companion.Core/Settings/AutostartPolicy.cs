namespace Mmx200Companion.Core.Settings;

/// <summary>Which runs of the app may look at and change the autostart of Windows.</summary>
public static class AutostartPolicy
{
    /// <summary>
    /// Only a normal start of a release build. A build under development and an automated check,
    /// which exits by itself, may run from a folder that is soon gone, so Windows must not be told
    /// to start them.
    /// </summary>
    public static bool UsesWindows(bool isDebugBuild, bool exitsByItself) => !isDebugBuild && !exitsByItself;
}
