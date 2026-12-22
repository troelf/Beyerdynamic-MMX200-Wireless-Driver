using System.IO;

namespace Mmx200Companion.App;

/// <summary>Where the app keeps its files, and which version it is.</summary>
internal static class AppPaths
{
    private const string FolderName = "Mmx200Companion";

    /// <summary>The folder of the settings and the profiles.</summary>
    public static string Settings { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName);

    public static string Logs { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName, "logs");

    public static string Version { get; } = typeof(AppPaths).Assembly.GetName().Version?.ToString(3) ?? "";
}
