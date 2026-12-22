namespace Mmx200Companion.Core.Tests;

/// <summary>A fresh temporary directory for one test, deleted afterwards.</summary>
internal sealed class TempDir : IDisposable
{
    private readonly string _root = System.IO.Directory.CreateTempSubdirectory("mmx200-").FullName;

    /// <summary>A directory that does not exist yet, as on the first start of the app.</summary>
    public string Path => System.IO.Path.Combine(_root, "data");

    public string File(string name) => System.IO.Path.Combine(Path, name);

    /// <summary>Writes a file into the directory, creating the latter if needed.</summary>
    public void Write(string name, string content)
    {
        System.IO.Directory.CreateDirectory(Path);
        System.IO.File.WriteAllText(File(name), content);
    }

    public void Dispose() => System.IO.Directory.Delete(_root, recursive: true);
}
