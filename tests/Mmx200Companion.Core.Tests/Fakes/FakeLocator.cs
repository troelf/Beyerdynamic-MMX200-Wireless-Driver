using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Tests.Fakes;

internal sealed class FakeLocator : IApoLocator
{
    public ApoStatus Status { get; set; } = ApoStatus.NotInstalled;

    /// <summary>The endpoints of the last call.</summary>
    public (string?, string?) Asked { get; private set; }

    public ApoStatus Detect(string? outputGuid, string? micGuid)
    {
        Asked = (outputGuid, micGuid);
        return Status;
    }
}
