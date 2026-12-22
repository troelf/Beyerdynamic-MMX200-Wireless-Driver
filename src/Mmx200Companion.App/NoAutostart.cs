#if DEBUG
using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.App;

/// <summary>Leaves the autostart of Windows alone. For builds under development.</summary>
internal sealed class NoAutostart : IAutostart
{
    public bool Enabled
    {
        get => false;
        set { }
    }
}
#endif
