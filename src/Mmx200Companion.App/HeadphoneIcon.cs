using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mmx200Companion.Core.Device;
using Icon = System.Drawing.Icon;

namespace Mmx200Companion.App;

/// <summary>
/// Draws the icon of the app: headphones, whose colour and marks tell the state of the headset. Drawn
/// anew for every size, so that it is always sharp.
/// </summary>
internal static class HeadphoneIcon
{
    // The drawing is laid out on a grid of 16 by 16, the size of a tray icon without scaling.
    private const double Grid = 16;

    private static readonly Color Warning = Color.FromRgb(0xF7, 0xA8, 0x1B);
    private static readonly Color WarningText = Color.FromRgb(0x20, 0x20, 0x20);

    /// <summary>For the title bars and the taskbar buttons of the windows.</summary>
    public static ImageSource ForWindows { get; } = Render(LinkState.Connected, SystemColors.AccentColor, 64);

    /// <param name="state">The state to show.</param>
    /// <param name="isLight">Whether the taskbar is light.</param>
    /// <param name="size">The size in pixels.</param>
    public static Icon ForTray(LinkState state, bool isLight, int size)
    {
        var colour = (state, isLight) switch
        {
            (LinkState.Connected, true) => SystemColors.AccentColorDark1,
            (LinkState.Connected, false) => SystemColors.AccentColorLight2,
            (_, true) => Color.FromRgb(0x6B, 0x6B, 0x6B),
            (_, false) => Color.FromRgb(0xA8, 0xA8, 0xA8),
        };
        return ToIcon(Render(state, colour, size), size);
    }

    private static BitmapFrame Render(LinkState state, Color colour, int size)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(size / Grid, size / Grid));
            Draw(context, state, new SolidColorBrush(colour));
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var frame = BitmapFrame.Create(bitmap);
        frame.Freeze();
        return frame;
    }

    private static void Draw(DrawingContext context, LinkState state, Brush brush)
    {
        // The headband, as an outline so that marks can be cut out of it, and the two ear cups.
        var band = Geometry.Parse("M 2.75,10 V 8.25 A 5.25,5.25 0 0 1 13.25,8.25 V 10")
            .GetWidenedPathGeometry(new Pen(null, 1.5));
        var headphones = new GeometryGroup { FillRule = FillRule.Nonzero };
        headphones.Children.Add(band);
        headphones.Children.Add(new RectangleGeometry(new Rect(1, 9, 4, 5), 1.25, 1.25));
        headphones.Children.Add(new RectangleGeometry(new Rect(11, 9, 4, 5), 1.25, 1.25));

        switch (state)
        {
            case LinkState.Disconnected:
                // With a gap on both sides, because the line has the same colour.
                var line = new LineGeometry(new Point(2, 2), new Point(14, 14));
                context.DrawGeometry(brush, null, Without(headphones, line, 3.25));
                context.DrawGeometry(null, RoundPen(brush, 1.5), line);
                break;

            case LinkState.DongleMissing:
                var triangle = Geometry.Parse("M 11,7.75 L 14.75,14.5 H 7.25 Z");
                context.DrawGeometry(brush, null, Without(headphones, triangle, 3));
                context.DrawGeometry(new SolidColorBrush(Warning), RoundPen(new SolidColorBrush(Warning), 1), triangle);
                context.DrawGeometry(new SolidColorBrush(WarningText), null, Geometry.Parse(
                    "M 10.4,9.5 H 11.6 V 12.25 H 10.4 Z M 10.4,13 H 11.6 V 14.2 H 10.4 Z"));
                break;

            default:
                context.DrawGeometry(brush, null, headphones);
                break;
        }
    }

    private static Geometry Without(Geometry geometry, Geometry mark, double gap)
    {
        var cut = mark.GetWidenedPathGeometry(new Pen(null, gap));
        var rest = Geometry.Combine(geometry, cut, GeometryCombineMode.Exclude, null);
        return Geometry.Combine(rest, mark, GeometryCombineMode.Exclude, null);
    }

    private static Pen RoundPen(Brush brush, double width) => new(brush, width)
    {
        StartLineCap = PenLineCap.Round,
        EndLineCap = PenLineCap.Round,
        LineJoin = PenLineJoin.Round,
    };

    /// <summary>An icon file in memory with this one image, which Windows allows to be a PNG.</summary>
    private static Icon ToIcon(BitmapFrame image, int size)
    {
        const int HeaderSize = 6 + 16;

        using var png = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(image);
        encoder.Save(png);

        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write((short)0);
        writer.Write((short)1); // an icon
        writer.Write((short)1); // with one image
        writer.Write((byte)size);
        writer.Write((byte)size);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((short)1); // colour planes
        writer.Write((short)32); // bits per pixel
        writer.Write((int)png.Length);
        writer.Write(HeaderSize);
        writer.Write(png.ToArray());

        file.Position = 0;
        return new Icon(file);
    }
}
