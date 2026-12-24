using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NXDiagnostic.Core.Reports;

namespace NXDiagnostic.App.Controls;

/// <summary>Charts for paper: light colors whatever the theme, legend included.</summary>
public static class ReportChartRenderer
{
    private const double Width = 680, Height = 230, LegendHeight = 26, Scale = 2.5;

    /// <returns>Null if there is nothing to draw.</returns>
    public static ReportChart? Render(string title, ChartData data)
    {
        if (!ChartPainter.HasData(data))
            return null;

        var ink = Frozen(0x5B, 0x67, 0x73);
        var painter = new ChartPainter(ink, Frozen(0xD5, 0xDB, 0xE1), ChartPalette.PaperBrush, Scale);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, Width, Height));
            var left = ChartPainter.Left;
            foreach (var series in data.Series)
            {
                var name = painter.Text(series.Name, ink);
                dc.DrawRoundedRectangle(ChartPalette.PaperBrush(series.Slot), null, new Rect(left, name.Height / 2 + 1, 14, 4), 2, 2);
                dc.DrawText(name, new Point(left + 20, 3));
                left += name.Width + 44;
            }

            painter.Draw(dc, data, ChartPainter.Plot(new Rect(0, LegendHeight, Width, Height - LegendHeight)),
                "0 min", ReportBuilder.Duration(TimeSpan.FromSeconds(data.WindowSeconds)));
        }

        var bitmap = new RenderTargetBitmap((int)(Width * Scale), (int)(Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return new ReportChart(title, new ReportImage(Png(bitmap), Width / Height));
    }

    /// <summary>Any picture Windows can open, reduced to what a report needs.</summary>
    /// <exception cref="Exception">The file is missing or is not a picture.</exception>
    public static ReportImage LoadLogo(string path)
    {
        const int MaxHeight = 400;
        using var stream = File.OpenRead(path);
        BitmapSource image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        if (image.PixelHeight > MaxHeight)
        {
            var scale = (double)MaxHeight / image.PixelHeight;
            image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
        }

        return new ReportImage(Png(image), (double)image.PixelWidth / image.PixelHeight);
    }

    private static byte[] Png(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
