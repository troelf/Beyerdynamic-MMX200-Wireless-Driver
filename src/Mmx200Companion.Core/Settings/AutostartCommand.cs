namespace Mmx200Companion.Core.Settings;

/// <summary>The command by which Windows starts the app when the user signs in.</summary>
public static class AutostartCommand
{
    /// <summary>The path in quotes, because it may contain blanks.</summary>
    public static string For(string exePath) => $"\"{exePath}\"";

    /// <summary>
    /// Whether the command starts this very file, and not, for example, a copy of the app in a folder
    /// it was moved from.
    /// </summary>
    /// <param name="command">The command as found in the registry; null if there is none.</param>
    /// <param name="exePath">The full path of the app.</param>
    public static bool Starts(string? command, string exePath) =>
        string.Equals(ExePathIn(command ?? ""), exePath, StringComparison.OrdinalIgnoreCase);

    // Without quotes, it is unclear where the path ends, so it only counts without arguments.
    private static string ExePathIn(string command)
    {
        var text = command.Trim();
        if (!text.StartsWith('"'))
            return text;

        var end = text.IndexOf('"', 1);
        return end < 0 ? "" : text[1..end];
    }
}
