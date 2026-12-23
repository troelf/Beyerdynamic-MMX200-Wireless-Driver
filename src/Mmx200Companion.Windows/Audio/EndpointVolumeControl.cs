using Mmx200Companion.Core.Audio;
using NAudio.CoreAudioApi;

namespace Mmx200Companion.Windows.Audio;

/// <summary>Volume and mute of one active audio endpoint.</summary>
/// <remarks>
/// <see cref="Level"/> and <see cref="Muted"/> may be used from any thread, because Windows allows
/// that for the volume interface. The rest belongs to the thread that created the object.
/// </remarks>
internal sealed class EndpointVolumeControl : IVolumeControl, IDisposable
{
    private readonly Action<string> _log;

    // Referenced for as long as the volume is in use: its finalizer would dispose the volume.
    private readonly MMDevice _device;
    private readonly AudioEndpointVolume _volume;

    // Never disposed, because a last notification may still arrive after Dispose().
    private readonly AutoResetEvent _changeSignal = new(false);

    private volatile bool _hasFailed;

    // Guards the volume against being disposed while in use, and the fields below.
    private readonly Lock _lock = new();
    private bool _disposed;
    private float _lastLevel;
    private bool _lastMuted;

    /// <summary>Takes over the device; both are disposed together.</summary>
    /// <param name="device">The device of the endpoint.</param>
    /// <param name="log">Receives a message for every failure, on any thread.</param>
    /// <exception cref="Exception">
    /// Volume and mute cannot be read. So the last known values always come from Windows.
    /// </exception>
    public EndpointVolumeControl(MMDevice device, Action<string> log)
    {
        _log = log;
        _device = device;
        _volume = device.AudioEndpointVolume;

        // Only a signal: Windows does not allow handlers of notifications to wait for anything.
        _volume.OnVolumeNotification += _ => _changeSignal.Set();

        try
        {
            _lastLevel = _volume.MasterVolumeLevelScalar;
            _lastMuted = _volume.Mute;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public event Action? Changed;

    /// <summary>
    /// Set after a change, to have the owner call <see cref="RaiseChanged"/>, and after the first
    /// failure.
    /// </summary>
    public WaitHandle ChangeSignal => _changeSignal;

    /// <summary>
    /// Whether Windows has refused something. This object may then never work again, for example
    /// because the audio service has been restarted, so the owner should replace it.
    /// </summary>
    public bool HasFailed => _hasFailed;

    public float Level
    {
        get
        {
            Try("reading the volume", () => _lastLevel = _volume.MasterVolumeLevelScalar);
            lock (_lock)
                return _lastLevel;
        }
        set
        {
            var level = Math.Clamp(value, 0f, 1f);
            Try("setting the volume", () => _volume.MasterVolumeLevelScalar = level);
        }
    }

    public bool Muted
    {
        get
        {
            Try("reading mute", () => _lastMuted = _volume.Mute);
            lock (_lock)
                return _lastMuted;
        }
        set => Try("setting mute", () => _volume.Mute = value);
    }

    public void RaiseChanged()
    {
        try
        {
            Changed?.Invoke();
        }
        catch (Exception e)
        {
            // Unhandled, it would end the whole process.
            _log($"event handler failed: {e}");
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            try
            {
                _volume.Dispose();
            }
            catch (Exception)
            {
                // The endpoint is gone, so there is nothing left to unsubscribe from.
            }

            // After a failure, the finalizers of NAudio would try again. Failing there ends the
            // whole process.
            GC.SuppressFinalize(_volume);
            GC.SuppressFinalize(_device);
        }
    }

    /// <summary>Accesses the volume under the lock.</summary>
    private void Try(string action, Action access)
    {
        string failure;
        lock (_lock)
        {
            try
            {
                if (!_disposed)
                {
                    access();
                    return;
                }

                failure = $"{action} failed: the endpoint is gone";
            }
            catch (Exception e)
            {
                // Not only COMException: .NET turns some of the error codes into other types.
                failure = $"{action} failed: {e.Message}";
                if (!_hasFailed)
                {
                    _hasFailed = true;
                    _changeSignal.Set();
                }
            }
        }

        _log(failure);
    }
}
