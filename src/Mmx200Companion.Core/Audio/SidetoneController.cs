using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Core.Audio;

/// <summary>
/// Switches the sidetone on and off on request, and off when the headset can no longer be reached.
/// </summary>
/// <remarks>
/// May be used from any thread. It never switches the sidetone on by itself, not even when
/// everything it has been switched off for is back.
/// </remarks>
public sealed class SidetoneController
{
    private readonly ISidetone _sidetone;

    // Keeps Enabled in step with the sidetone. Never held while raising an event.
    private readonly Lock _lock = new();
    private volatile bool _enabled;

    /// <summary>Does not take over the sidetone: the caller disposes it.</summary>
    public SidetoneController(ISidetone sidetone)
    {
        _sidetone = sidetone;
        _sidetone.Stopped += Disable;
    }

    public bool Enabled => _enabled;

    /// <summary>
    /// Raised after <see cref="Enabled"/> has changed, on the thread that caused it: the one that
    /// called a method here or, after a failure, a background thread.
    /// </summary>
    public event Action? EnabledChanged;

    /// <summary>
    /// Starts the sidetone. If that is not possible, it stays disabled; see <see cref="Enabled"/>.
    /// </summary>
    /// <returns>Whether to tell the user now that the sidetone is delayed.</returns>
    public bool Enable(bool noticeAlreadyShown)
    {
        Switch(on: true);
        return _enabled && !noticeAlreadyShown;
    }

    public void Disable() => Switch(on: false);

    public void OnLinkState(LinkState state)
    {
        if (state is LinkState.Disconnected or LinkState.DongleMissing)
            Disable();
    }

    public void OnEndpointsChanged(bool bothPresent)
    {
        if (!bothPresent)
            Disable();
    }

    private void Switch(bool on)
    {
        lock (_lock)
        {
            if (on)
                _sidetone.Start();
            else
                _sidetone.Stop();

            var isEnabled = on && _sidetone.Running;
            if (_enabled == isEnabled)
                return;

            _enabled = isEnabled;
        }

        EnabledChanged?.Invoke();
    }
}
