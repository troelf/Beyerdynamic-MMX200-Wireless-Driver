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

    // Our own ending, so that we never touch the temporary files of others.
    private const string TempSuffix = ".mmx200-tmp";

    private const int EditAttempts = 5, MoveAttempts = 10;

    private static readonly TimeSpan MoveRetryDelay = TimeSpan.FromMilliseconds(10);

    /// <summary>The result of the last <see cref="Refresh"/>; not installed before the first one.</summary>
    public ApoStatus Status { get; private set; } = ApoStatus.NotInstalled;

    /// <summary>Why the last <see cref="Apply"/> failed; null if it did not.</summary>
    public string? LastError { get; private set; }

    /// <summary>
    /// Whether "config.txt" contains entries of the user or of other programs, which can change the
    /// sound as well. As of the last <see cref="Refresh"/> or <see cref="Apply"/>.
    /// </summary>
    public bool HasOtherEntries { get; private set; }

    /// <summary>
    /// For tests: called before every attempt to put a new file in place, with the path of the file.
    /// </summary>
    internal Action<string>? BeforeMove { get; set; }

    /// <summary>
    /// Looks for Equalizer APO and for other entries in its "config.txt" again. Changes no files.
    /// </summary>
    /// <param name="outputGuid">The output endpoint in braces; null if there is none.</param>
    /// <param name="micGuid">The microphone endpoint in braces; null if there is none.</param>
    public void Refresh(string? outputGuid, string? micGuid)
    {
        Status = locator.Detect(outputGuid, micGuid);
        if (Status is not { Installed: true, ConfigDir: { } dir })
        {
            HasOtherEntries = false;
            return;
        }

        try
        {
            // As it will be after the setup, which may comment out some lines.
            var content = Decode(ReadIfExists(Path.Combine(dir, ConfigName)) ?? []);
            HasOtherEntries = ConfigTxtEditor.HasOtherEntries(Edit(content));
        }
        catch (Exception e) when (IsIoError(e))
        {
            log?.Invoke($"Cannot read {ConfigName} in {dir}: {e.Message}");
        }
    }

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
            var settings = Encoding.UTF8.GetBytes(EqConfigWriter.Build(output, mic));
            TryReplace(Path.Combine(dir, FileName), settings, overwrite: true);
            UpdateConfig(dir);
        }
        catch (Exception e) when (IsIoError(e))
        {
            LastError = e.Message;
            log?.Invoke($"Cannot write the equalizer files in {dir}: {e.Message}");
        }
    }

    /// <summary>
    /// Edits "config.txt", which the user and other programs edit as well. If it changes in the
    /// meantime, the edit starts again with the new content.
    /// </summary>
    private void UpdateConfig(string dir)
    {
        var path = Path.Combine(dir, ConfigName);
        for (var attempt = 0; attempt < EditAttempts; attempt++)
        {
            var original = ReadIfExists(path);
            var content = Decode(original ?? []);
            var updated = Edit(content);
            HasOtherEntries = ConfigTxtEditor.HasOtherEntries(updated);
            if (updated == content)
                return;

            if (original is not null)
                CreateBackup(dir, original);

            if (TryReplace(path, Encode(updated), overwrite: original is not null, () => HasContent(path, original)))
                return;
        }

        throw new IOException($"{path} is being changed by another program all the time.");
    }

    private static string Edit(string content)
    {
        // Only when setting up: whoever enables these lines again later wants to keep them.
        if (!ConfigTxtEditor.HasInclude(content) && ConfigTxtEditor.IsFactoryDefault(content))
            content = ConfigTxtEditor.DisableFactoryDefaults(content);

        return ConfigTxtEditor.EnsureIncludeFirst(content);
    }

    private void CreateBackup(string dir, byte[] original)
    {
        var path = Path.Combine(dir, BackupName);
        if (!File.Exists(path))
            TryReplace(path, original, overwrite: false);
    }

    private static byte[]? ReadIfExists(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    /// <param name="path">The file.</param>
    /// <param name="expected">The expected content; null if there should be no file.</param>
    private static bool HasContent(string path, byte[]? expected)
    {
        var current = ReadIfExists(path);
        return current is null || expected is null
            ? current == expected
            : current.AsSpan().SequenceEqual(expected);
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

    /// <summary>Puts a file with this content in place, by way of a temporary one.</summary>
    /// <remarks>
    /// Equalizer APO reads its files a few milliseconds after every change in the folder, in every
    /// audio stream. A file cannot be replaced while it is being read, so this is tried several times.
    /// </remarks>
    /// <param name="path">The file.</param>
    /// <param name="content">Its new content.</param>
    /// <param name="overwrite">Whether the file may exist.</param>
    /// <param name="isStillWanted">Asked right before every try; null stands for always.</param>
    /// <returns>False if it was not wanted any more. Then the file has not been changed.</returns>
    private bool TryReplace(string path, byte[] content, bool overwrite, Func<bool>? isStillWanted = null)
    {
        // A crash while writing must not leave half a file behind.
        var temp = path + TempSuffix;
        try
        {
            File.WriteAllBytes(temp, content);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    BeforeMove?.Invoke(path);
                    if (isStillWanted?.Invoke() == false)
                        return false;

                    File.Move(temp, path, overwrite);
                    return true;
                }
                catch (Exception e) when (IsIoError(e) && attempt < MoveAttempts)
                {
                    Thread.Sleep(MoveRetryDelay);
                }
            }
        }
        finally
        {
            DeleteTemp(temp);
        }
    }

    private static void DeleteTemp(string temp)
    {
        try
        {
            File.Delete(temp);
        }
        catch (Exception e) when (IsIoError(e))
        {
            // Must not hide the actual error. The next Apply() overwrites the file.
        }
    }

    private static bool IsIoError(Exception e) => e is IOException or UnauthorizedAccessException;
}
