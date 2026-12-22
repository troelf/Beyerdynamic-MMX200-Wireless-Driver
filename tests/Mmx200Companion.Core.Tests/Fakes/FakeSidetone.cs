using Mmx200Companion.Core.Audio;

namespace Mmx200Companion.Core.Tests.Fakes;

internal sealed class FakeSidetone : ISidetone
{
    public bool CanStart { get; set; } = true;

    public bool Running { get; private set; }

    public float Level { get; set; } = 1;

    public event Action? Stopped;

    public void Start() => Running |= CanStart;

    public void Stop() => Running = false;

    public void Fail()
    {
        Running = false;
        Stopped?.Invoke();
    }

    public void Dispose() => Stop();
}
