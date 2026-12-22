namespace Mmx200Companion.Core.Settings;

/// <summary>What came of reading a file in the data folder of the app.</summary>
public enum LoadResult
{
    /// <summary>The content has been read.</summary>
    Stored,

    /// <summary>There is no file, as on the first start of the app.</summary>
    Missing,

    /// <summary>The content is unusable. The file has been moved aside.</summary>
    Corrupt,

    /// <summary>
    /// There is a file that could neither be read nor moved aside. Writing it would destroy its
    /// content.
    /// </summary>
    Unreadable,
}
