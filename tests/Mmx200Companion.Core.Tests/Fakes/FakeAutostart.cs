using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Tests.Fakes;

internal sealed class FakeAutostart : IAutostart
{
    private bool _enabled;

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
