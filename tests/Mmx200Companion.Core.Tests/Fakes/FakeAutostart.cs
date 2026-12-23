using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Tests.Fakes;

internal sealed class FakeAutostart : IAutostart
{
    private bool _enabled;

    /// <summary>False stands for the runs that leave the autostart of Windows alone.</summary>
    public bool IsManaged { get; init; } = true;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            WriteCount++;
        }
    }

    public int WriteCount { get; private set; }
}
