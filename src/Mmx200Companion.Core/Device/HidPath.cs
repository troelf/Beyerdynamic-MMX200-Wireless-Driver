using System.Globalization;
using System.Text.RegularExpressions;

namespace Mmx200Companion.Core.Device;

/// <summary>Reads the USB ids out of a Windows HID device path.</summary>
public static partial class HidPath
{
    /// <summary>
    /// Finds the ids in a path such as <c>\\?\hid#vid_2e50&amp;pid_002f&amp;mi_00&amp;col02#…</c>.
    /// Returns false, with both ids 0, for paths without them (Bluetooth or virtual devices).
    /// </summary>
    public static bool TryParseIds(string devicePath, out ushort vid, out ushort pid)
    {
        vid = 0;
        pid = 0;

        var match = UsbIds().Match(devicePath);
        if (!match.Success)
            return false;

        vid = ParseHex(match.Groups["vid"].ValueSpan);
        pid = ParseHex(match.Groups["pid"].ValueSpan);
        return true;
    }

    private static ushort ParseHex(ReadOnlySpan<char> digits) =>
        ushort.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    [GeneratedRegex(
        "#vid_(?<vid>[0-9a-f]{4})&pid_(?<pid>[0-9a-f]{4})[&#]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsbIds();
}
