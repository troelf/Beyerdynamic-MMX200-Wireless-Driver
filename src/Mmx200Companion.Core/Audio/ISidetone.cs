namespace Mmx200Companion.Core.Audio;

/// <summary>Plays the microphone of the headset back on the headset, so users hear themselves.</summary>
/// <remarks>
/// <para>
/// All members may be used from any thread, repeatedly and in any order, and do not throw.
/// <see cref="Start"/> does nothing if it is already running, if an endpoint is missing or after
/// <see cref="IDisposable.Dispose"/>. It returns when the sidetone is running or has failed to
/// start, so <see cref="Running"/> tells the result.
/// </para>
/// <para>
/// <see cref="Stop"/> and <see cref="IDisposable.Dispose"/> do not wait until the audio devices
/// are closed, so what has already been recorded can still be heard for a few hundredths of a
/// second.
/// </para>
/// </remarks>
public interface ISidetone : IDisposable
{
    bool Running { get; }

    /// <summary>
    /// The volume of the sidetone, 0…1; 0 is silent. Values outside are limited to this range. It
    /// takes effect at once, and is kept while the sidetone is stopped. Initially 1.
    /// </summary>
    float Level { get; set; }

    void Start();

    void Stop();

    /// <summary>
    /// Raised on a background thread when the sidetone has stopped because of a failure, for
    /// example because the dongle was unplugged. Not raised after <see cref="Stop"/>, nor if it
    /// could not be started at all.
    /// </summary>
    event Action? Stopped;
}
