using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Mmx200Companion.Core.Device;

namespace Mmx200Companion.App;

/// <summary>A converter for showing something that cannot be edited.</summary>
internal abstract class DisplayConverter : IValueConverter
{
    public abstract object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Shows an element only if the value is true or, if it is no bool, neither empty nor 0.</summary>
internal sealed class VisibleIfConverter : DisplayConverter
{
    /// <summary>Shows the element only if that is not the case.</summary>
    public bool IsInverted { get; set; }

    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value is not (null or false or "" or 0)) != IsInverted ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>The centre of a band as on the usual equalizers: "500", "1k".</summary>
internal sealed class HzConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int hz ? hz < 1000 ? $"{hz}" : $"{hz / 1000}k" : null;
}

/// <summary>A gain with its sign: "+2.5 dB".</summary>
internal sealed class GainConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double gain ? gain.ToString("+0.0;\u22120.0;0.0", culture) + " dB" : null;
}

/// <summary>A channel of the dongle by its usage page: "FF90".</summary>
internal sealed class ChannelConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is HidChannel channel ? UsagePageMap.ToUsagePage(channel).ToString("X4", culture) : null;
}

/// <summary>The bytes of a report: "55 6B 00".</summary>
internal sealed class BytesConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is byte[] bytes ? BitConverter.ToString(bytes).Replace('-', ' ') : null;
}
