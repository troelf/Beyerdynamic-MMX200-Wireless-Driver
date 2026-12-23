namespace Mmx200Companion.Core.Audio;

/// <summary>Volume and mute of one audio endpoint, as Windows shows them.</summary>
/// <remarks>
/// May be used from any thread and never throws. If Windows refuses it, or once the endpoint is
/// gone, setting has no effect and reading returns the last known value. So only reading tells
/// whether a change has been accepted.
/// </remarks>
public interface IVolumeControl
{
    /// <summary>The master volume, 0…1. Values outside are limited to this range.</summary>
    float Level { get; set; }

    bool Muted { get; set; }

    /// <summary>
    /// Raised on a background thread when volume or mute has changed, no matter whether through
    /// this object, another program or the device. Quick successive changes may be combined.
    /// </summary>
    event Action? Changed;
}
