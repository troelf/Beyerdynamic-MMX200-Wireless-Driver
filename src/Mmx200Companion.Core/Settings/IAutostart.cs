namespace Mmx200Companion.Core.Settings;

/// <summary>Whether Windows starts the app when the user signs in.</summary>
public interface IAutostart
{
    /// <summary>
    /// Whether this app may look at and change the autostart at all; always the same. If not,
    /// <see cref="Enabled"/> says nothing about Windows, and setting it has no effect.
    /// </summary>
    bool IsManaged { get; }

    /// <summary>Never throws. If a change is not possible, the value stays as it is.</summary>
    bool Enabled { get; set; }
}
