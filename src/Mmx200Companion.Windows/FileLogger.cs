using Mmx200Companion.Core.Logging;

namespace Mmx200Companion.Windows;

/// <summary>
/// Writes messages to one file per day and deletes the files that are too old. Thread-safe. Nothing
/// here ever throws: the services log from background threads, where an exception would end the app,
/// and an app without a log is better than none.
/// </summary>
/// <param name="dir">The folder of the files; created if needed.</param>
public sealed class FileLogger(string dir) : IDisposable
{
    private readonly Lock _lock = new();

    private StreamWriter? _file;
    private DateOnly _day;
    private bool _isDisposed;

    /// <summary>Writes the message to the disk at once. Does nothing after <see cref="Dispose"/>.</summary>
    public void Write(string message)
    {
        try
        {
            lock (_lock)
            {
                if (_isDisposed)
                    return;

                var now = DateTimeOffset.Now;
                var day = DateOnly.FromDateTime(now.DateTime);
                if (_file is null || day != _day)
                    Open(day);

                _file?.WriteLine(LogFiles.Line(now, message));
            }
        }
        catch (Exception)
        {
            // The next message is another try with a new file.
            Close();
        }
    }

    public void Dispose()
    {
        lock (_lock)
            _isDisposed = true;

        Close();
    }

    private void Open(DateOnly day)
    {
        Close();
        Directory.CreateDirectory(dir);

        // Others may read the file while the app is running.
        var stream = new FileStream(
            Path.Combine(dir, LogFiles.NameFor(day)),
            FileMode.Append,
            FileAccess.Write,
            FileShare.Read);
        _file = new StreamWriter(stream) { AutoFlush = true };
        _day = day;
        DeleteOldFiles();
    }

    private void Close()
    {
        try
        {
            lock (_lock)
            {
                var file = _file;
                _file = null;
                file?.Dispose();
            }
        }
        catch (Exception)
        {
            // What could not be written is lost.
        }
    }

    private void DeleteOldFiles()
    {
        try
        {
            var names = Directory.EnumerateFiles(dir).Select(path => Path.GetFileName(path));
            foreach (var name in LogFiles.ToDelete(names))
                File.Delete(Path.Combine(dir, name));
        }
        catch (Exception)
        {
            // Tried again when the next file is started.
        }
    }
}
