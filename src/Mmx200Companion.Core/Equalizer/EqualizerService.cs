using System.Text;

namespace Mmx200Companion.Core.Equalizer;

/// <summary>
/// Hands the equalizer settings to Equalizer APO: writes them into a file of our own in its config
/// folder and makes sure that its "config.txt" includes that file. Equalizer APO notices changes by
/// itself. To be used by one thread at a time.
/// </summary>
/// <param name="locator">Finds Equalizer APO.</param>
/// <param name="log">Receives a message for every problem with the files.</param>
public sealed class EqualizerService(IApoLocator locator, Action<string>? log = null)
{
    /// <summary>The names of our own file and of the copy of the original "config.txt".</summary>
    public const string FileName = "mmx200-companion.txt", BackupName = "config.txt.mmx200-backup";

    private const string ConfigName = "config.txt";

    private const int MoveAttempts = 10;

    private static readonly TimeSpan MoveRetryDelay = TimeSpan.FromMilliseconds(10);

    /// <summary>The result of the last <see cref="Refresh"/>; not installed before the first one.</summary>
    public ApoStatus Status { get; private set; } = ApoStatus.NotInstalled;

    /// <summary>Why the last <see cref="Apply"/> failed; null if it did not.</summary>
    public string? LastError { get; private set; }

    /// <summary>Looks for Equalizer APO again.</summary>
    /// <param name="outputGuid">The output endpoint in braces; null if there is none.</param>
    /// <param name="micGuid">The microphone endpoint in braces; null if there is none.</param>
    public void Refresh(string? outputGuid, string? micGuid) => Status = locator.Detect(outputGuid, micGuid);

    /// <summary>
    /// Makes the settings effective. Does nothing if Equalizer APO is not installed. IO errors are
    /// logged and kept in <see cref="LastError"/>, not thrown.
    /// </summary>
    public void Apply(EqSide output, EqSide mic)
    {
        LastError = null;
        if (Status is not { Installed: true, ConfigDir: { } dir })
            return;

        try
        {
            // Our file comes first, so that "config.txt" never includes a missing one.
            Replace(Path.Combine(dir, FileName), Encoding.UTF8.GetBytes(EqConfigWriter.Build(output, mic)));
            UpdateConfig(dir);
        }
        catch (Exception e) when (IsIoError(e))
        {
            LastError = e.Message;
            log?.Invoke($"Cannot write the equalizer files in {dir}: {e.Message}");
        }
    }

    private static void UpdateConfig(string dir)
    {
        var path = Path.Combine(dir, ConfigName);
        var original = File.Exists(path) ? File.ReadAllBytes(path) : null;

        var content = Decode(original ?? []);
        var updated = ConfigTxtEditor.IsFactoryDefault(content)
            ? ConfigTxtEditor.DisableFactoryDefaults(content)
            : content;
        updated = ConfigTxtEditor.EnsureIncludeFirst(updated);
        if (updated == content)
            return;

        var backup = Path.Combine(dir, BackupName);
        if (original is not null && !File.Exists(backup))
            Replace(backup, original);

        Replace(path, Encode(updated));
    }

    // The file may be in UTF-8 or in any code page. As Latin-1, every byte is one character, so that
    // all of them survive. The byte order mark becomes the character that the editor knows.
    private static string Decode(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith(Encoding.UTF8.Preamble)
            ? "\uFEFF" + Encoding.Latin1.GetString(bytes[Encoding.UTF8.Preamble.Length..])
            : Encoding.Latin1.GetString(bytes);

    private static byte[] Encode(string content) =>
        content.StartsWith('\uFEFF')
            ? [.. Encoding.UTF8.Preamble, .. Encoding.Latin1.GetBytes(content[1..])]
            : Encoding.Latin1.GetBytes(content);

    private static void Replace(string path, byte[] content)
    {
        // A crash while writing must not leave half a file behind.
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, content);
        try
        {
            MoveWhenUnused(temp, path);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    // Equalizer APO reads its files a few milliseconds after every change in the folder, in every
    // audio stream. A file cannot be replaced while it is being read.
    private static void MoveWhenUnused(string source, string target)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(source, target, overwrite: true);
                return;
            }
            catch (Exception e) when (IsIoError(e) && attempt < MoveAttempts)
            {
                Thread.Sleep(MoveRetryDelay);
            }
        }
    }

    private static bool IsIoError(Exception e) => e is IOException or UnauthorizedAccessException;
}
