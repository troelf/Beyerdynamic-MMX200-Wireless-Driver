using System.Text.Json;

namespace Mmx200Companion.Core.Settings;

/// <summary>
/// One JSON file in the data folder of the app. IO errors are reported to the log and never thrown.
/// </summary>
internal sealed class JsonFile<T>(string dir, string name, Action<string>? log)
    where T : class
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _path = Path.Combine(dir, name);

    /// <summary>
    /// Reads the file. A file with unusable content is moved to "name.bad", replacing an older one.
    /// </summary>
    /// <param name="content">The content; null if there is none to use.</param>
    /// <returns>
    /// False if there is a file whose content could neither be read nor moved aside, so that
    /// writing the file would destroy it.
    /// </returns>
    public bool TryRead(out T? content)
    {
        content = null;
        try
        {
            var json = File.ReadAllText(_path);
            content = JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new JsonException("The file only contains null.");
            return true;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception e) when (IsIoError(e))
        {
            log?.Invoke($"Cannot read {_path}: {e.Message}");
            return false;
        }
        catch (JsonException e)
        {
            log?.Invoke($"Cannot parse {_path}, moving it to {name}.bad: {e.Message}");
            return TryMoveAside();
        }
    }

    /// <summary>Replaces the file, creating the folder if needed.</summary>
    public void Write(T content)
    {
        try
        {
            Directory.CreateDirectory(dir);

            // A crash while writing must not leave half a file behind.
            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(content, Options));
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception e) when (IsIoError(e))
        {
            log?.Invoke($"Cannot write {_path}: {e.Message}");
        }
    }

    /// <summary>Copies the file to "name.bad", replacing an older one.</summary>
    /// <returns>False if there is a file that could not be copied.</returns>
    public bool TryCopyAside()
    {
        try
        {
            File.Copy(_path, _path + ".bad", overwrite: true);
            log?.Invoke($"{_path} could not be read and will be replaced, a copy is in {name}.bad");
            return true;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception e) when (IsIoError(e))
        {
            log?.Invoke($"Cannot copy {_path} to {name}.bad: {e.Message}");
            return false;
        }
    }

    private bool TryMoveAside()
    {
        try
        {
            File.Move(_path, _path + ".bad", overwrite: true);
            return true;
        }
        catch (Exception e) when (IsIoError(e))
        {
            log?.Invoke($"Cannot move {_path} aside: {e.Message}");
            return false;
        }
    }

    private static bool IsIoError(Exception e) => e is IOException or UnauthorizedAccessException;
}
