using Mmx200Companion.Core.Audio;

namespace Mmx200Companion.Core.Tests.Fakes;

internal sealed class FakeVolume(float level = 0.5f) : IVolumeControl
{
    private float _level = level;
    private bool _muted;

    /// <summary>Whether the code under test has set the level.</summary>
    public bool WasSet { get; private set; }

    public float Level
    {
        get => _level;
        set
        {
            WasSet = true;
            ChangeTo(value, _muted);
        }
    }

    public bool Muted
    {
        get => _muted;
        set => ChangeTo(_level, value);
    }

    public event Action? Changed;

    /// <summary>What is subscribed now; null for nothing.</summary>
    public Action? Subscribers => Changed;

    /// <summary>A change by another program.</summary>
    public void ChangeTo(float level, bool muted = false)
    {
        _level = level;
        _muted = muted;
        Changed?.Invoke();
    }
}
