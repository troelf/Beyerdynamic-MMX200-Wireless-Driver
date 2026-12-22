using Mmx200Companion.Core.Audio;

namespace Mmx200Companion.Core.Tests.Fakes;

/// <summary>Has no endpoints at first.</summary>
internal sealed class FakeAudioEndpoints : IAudioEndpoints
{
    public const string OutputGuid = "{03974355-2716-4cb8-9290-1a61678792d3}";
    public const string MicGuid = "{82b1f11e-6a46-44bf-b0a9-4649a0b67b07}";

    public EndpointInfo? Output =>
        OutputVolume is null ? null : new("{0.0.0.00000000}." + OutputGuid, OutputGuid, "Output");

    public EndpointInfo? Mic =>
        MicVolume is null ? null : new("{0.0.1.00000000}." + MicGuid, MicGuid, "Mic");

    public IVolumeControl? OutputVolume { get; private set; }

    public IVolumeControl? MicVolume { get; private set; }

    public event Action? EndpointsChanged;

    /// <summary>What is subscribed now; null for nothing.</summary>
    public Action? Subscribers => EndpointsChanged;

    /// <summary>Replaces the endpoints; null for none.</summary>
    public void Replace(FakeVolume? output, FakeVolume? mic)
    {
        OutputVolume = output;
        MicVolume = mic;
        EndpointsChanged?.Invoke();
    }

    public void Dispose()
    {
    }
}
