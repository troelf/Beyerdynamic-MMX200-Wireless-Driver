using System.Globalization;
using Mmx200Companion.App.Resources;
using Mmx200Companion.Core.Device;

namespace Mmx200Companion.App;

/// <summary>Names the state of the headset.</summary>
internal sealed class LinkText : DisplayConverter
{
    public static string For(LinkState state) => state switch
    {
        LinkState.Connected => Strings.StateConnected,
        LinkState.Disconnected => Strings.StateDisconnected,
        LinkState.DongleMissing => Strings.StateDongleMissing,
        _ => Strings.StateUnknown,
    };

    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is LinkState state ? For(state) : null;
}
