using Mmx200Companion.Core.Audio;

namespace Mmx200Companion.Core.Tests.Fakes;

internal sealed class FakeVolume(float level = 0.5f) : IVolumeControl
{
    private float _level = level;
    private bool _muted;

    /// <summary>Whether setting has no effect, as when Windows refuses it.</summary>
    public bool IsRefusing { get; set; }

    /// <summary>The highest level the device can do.</summary>
    public float MaxLevel { get; set; } = 1;

    /// <summary>Whether the code under test has set the level.</summary>
    public bool WasSet { get; private set; }

    public float Level
    {
        get => _level;
        set
        {
            WasSet = true;
            if (!IsRefusing)
                ChangeTo(Math.Min(value, MaxLevel), _muted);
        }
    }

    public bool Muted
    {
        get => _muted;
        set
        {
            if (!IsRefusing)
                ChangeTo(_level, value);
        }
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
