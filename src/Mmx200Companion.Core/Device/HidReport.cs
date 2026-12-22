namespace Mmx200Companion.Core.Device;

/// <summary>One input report read from the dongle.</summary>
/// <param name="Time">When the report was read.</param>
/// <param name="Channel">The collection it came from.</param>
/// <param name="Data">
/// The bytes of the report; byte 0 is the report id. Every report has its own array, never a
/// reused read buffer, so it may be kept.
/// </param>
public sealed record HidReport(DateTimeOffset Time, HidChannel Channel, byte[] Data);
