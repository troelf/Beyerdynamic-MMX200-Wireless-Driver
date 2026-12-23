using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.App;

/// <summary>
/// Leaves the autostart of Windows alone. For the runs that <see cref="AutostartPolicy"/> keeps away
/// from it.
/// </summary>
internal sealed class NoAutostart : IAutostart
{
    public bool IsManaged => false;

    public bool Enabled
    {
        get => false;
        set { }
    }
}
