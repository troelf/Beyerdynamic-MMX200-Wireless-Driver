namespace Mmx200Companion.Core.Device;

/// <summary>One input report read from the dongle. Byte 0 of the data is the report id.</summary>
public sealed record HidReport(DateTimeOffset Time, HidChannel Channel, byte[] Data);
