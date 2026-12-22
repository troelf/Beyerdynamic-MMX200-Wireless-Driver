namespace Mmx200Companion.Core.Settings;

/// <summary>Whether Windows starts the app when the user signs in.</summary>
public interface IAutostart
{
    /// <summary>Never throws. If a change is not possible, the value stays as it is.</summary>
    bool Enabled { get; set; }
}
