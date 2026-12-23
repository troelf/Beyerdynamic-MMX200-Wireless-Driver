namespace Mmx200Companion.Core.Audio;

/// <summary>An audio endpoint of the dongle.</summary>
/// <param name="Id">The id by which Windows finds the endpoint.</param>
/// <param name="Guid">The GUID part of the id, in braces and lower-case.</param>
/// <param name="Name">The name as shown by Windows, for display only.</param>
public sealed record EndpointInfo(string Id, string Guid, string Name);

/// <summary>
/// Keeps track of the two audio endpoints of the dongle. All other audio devices are ignored,
/// even if one of them is the default device.
/// </summary>
/// <remarks>
/// <para>What users can rely on:</para>
/// <list type="bullet">
/// <item>A property is null while there is no such active endpoint. An endpoint and its volume
/// are only ever available together.</item>
/// <item>When an endpoint disappears or comes back, or when its volume has failed, its properties
/// are replaced, never updated in place. Whoever has subscribed to
/// <see cref="IVolumeControl.Changed"/> has to subscribe again to the new object.</item>
/// <item>All events, including those of the volumes, are raised on one background thread, one
/// after the other. A handler that takes long holds up the following ones.</item>
/// </list>
/// <para>
/// <see cref="IDisposable.Dispose"/> ends the monitoring. It may be called from an event handler
/// and more than once. It does not wait for the background thread, so an event that is just being
/// raised can still arrive; no others follow.
/// </para>
/// </remarks>
public interface IAudioEndpoints : IDisposable
{
    EndpointInfo? Output { get; }

    EndpointInfo? Mic { get; }

    IVolumeControl? OutputVolume { get; }

    IVolumeControl? MicVolume { get; }

    /// <summary>Raised after the properties have been replaced.</summary>
    event Action? EndpointsChanged;
}
