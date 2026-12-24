using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NXDiagnostic.Core.Reports;

namespace NXDiagnostic.App.Controls;

/// <summary>NX Computer's logo as vectors, so it is sharp at any size, on screen and on paper.</summary>
public static class Brand
{
    public const string Program = "NX Diagnostic";
    public const string DeveloperSite = "https://skyguard.com.ar";

    /// <summary>The program's name under the mark, with the wide spacing of the logo, which WPF cannot set.</summary>
    public const string ProgramWordmark = "D\u2009i\u2009a\u2009g\u2009n\u2009o\u2009s\u2009t\u2009i\u2009c";

    /// <summary>The company's name, for the logo on the reports.</summary>
    private const string CompanyWordmark = "C\u2009o\u2009m\u2009p\u2009u\u2009t\u2009e\u2009r";

    public static readonly Color Violet = Color.FromRgb(0x7B, 0x2C, 0xFE);

    public static SolidColorBrush VioletBrush { get; } = (SolidColorBrush)new SolidColorBrush(Violet).GetAsFrozen();

    private const string Letters =
        "M0,95 L1062,992 935,992 91,276 91,992 0,992 Z M0,0 L105,0 574,399 517,451 0,21 Z M1026,0 L1118,0 1118,959 1026,883 Z";
    private const string Cross =
        "M574,399 L1026,781 1026,883 517,451 Z M941,79 L941,111 675,420 612,367 Z M383,587 L444,639 158,887 158,855 Z";

    private static readonly Size MarkSize = new(1118, 992);

    public static ImageSource Mark { get; } = CreateMark(Brushes.White);

    /// <summary>The company's full logo in dark letters, because the original white ones would vanish on paper.</summary>
    public static ReportImage PaperLogo()
    {
        const double Width = 560, Height = 440, Scale = 1.5, MarkHeight = 310;
        var ink = new SolidColorBrush(Color.FromRgb(0x14, 0x10, 0x1F));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, Width, Height));
            var markWidth = MarkHeight * MarkSize.Width / MarkSize.Height;
            dc.DrawImage(CreateMark(ink), new Rect((Width - markWidth) / 2, 4, markWidth, MarkHeight));
            var name = new FormattedText(
                CompanyWordmark, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 88, ink, Scale);
            dc.DrawText(name, new Point((Width - name.Width) / 2, MarkHeight + 4));
        }

        var bitmap = new RenderTargetBitmap((int)(Width * Scale), (int)(Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return new ReportImage(stream.ToArray(), Width / Height);
    }

    private static DrawingImage CreateMark(Brush letters)
    {
        var violet = new LinearGradientBrush(Color.FromRgb(0x83, 0x35, 0xFF), Color.FromRgb(0x64, 0x20, 0xF2), 45);
        var image = new DrawingImage(new DrawingGroup
        {
            Children =
            {
                // Fixes the size: a drawing is otherwise only as big as its shapes.
                new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(MarkSize))),
                new GeometryDrawing(letters, null, Geometry.Parse(Letters)),
                new GeometryDrawing(violet, null, Geometry.Parse(Cross)),
            },
        });
        image.Freeze();
        return image;
    }
}
