using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Resources;

namespace NXDiagnostic.App.Controls;

/// <summary>Lines over time, drawn directly by WPF. Pointing at it shows the values at that moment.</summary>
public sealed class TrendChart : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(ChartData), typeof(TrendChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private double? _pointer;

    public ChartData? Data
    {
        get => (ChartData?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _pointer = e.GetPosition(this).X;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _pointer = null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        // A transparent background makes the whole area react to the pointer.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));

        var plot = ChartPainter.Plot(new Rect(RenderSize));
        if (plot.Width < 40 || plot.Height < 40)
            return;

        var muted = Theme("TextFillColorSecondaryBrush");
        var painter = new ChartPainter(
            muted, Theme("DividerStrokeColorDefaultBrush"), ChartPalette.Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (Data is not { } data || !ChartPainter.HasData(data))
        {
            var empty = painter.Text(Strings.ChartEmpty, muted);
            dc.DrawText(empty, new Point(plot.X + (plot.Width - empty.Width) / 2, plot.Y + (plot.Height - empty.Height) / 2));
            return;
        }

        var (x, y) = painter.Draw(dc, data, plot, "−" + Duration(data.WindowSeconds), Strings.Now);
        if (_pointer is { } pointer && pointer >= plot.X && pointer <= plot.Right)
        {
            var seconds = data.Now - data.WindowSeconds + (pointer - plot.X) / plot.Width * data.WindowSeconds;
            DrawPointer(dc, painter, data, plot, seconds, x, y);
        }
    }

    private void DrawPointer(
        DrawingContext dc, ChartPainter painter, ChartData data, Rect plot, double seconds, Func<double, double> x, Func<double, double> y)
    {
        var points = data.Series.Select(s => (Series: s, Index: Nearest(s.X, seconds)))
            .Where(p => p.Index >= 0 && double.IsFinite(p.Series.Y[p.Index])).ToList();
        if (points.Count == 0)
            return;

        var at = points[0].Series.X[points[0].Index];
        var line = Math.Round(x(at)) + 0.5;
        dc.DrawLine(new Pen(Theme("TextFillColorTertiaryBrush"), 1), new Point(line, plot.Y), new Point(line, plot.Bottom));

        var surface = Theme("ApplicationBackgroundBrush");
        foreach (var (series, index) in points)
            dc.DrawEllipse(ChartPalette.Brush(series.Slot), new Pen(surface, 2), new Point(x(series.X[index]), y(series.Y[index])), 5, 5);

        var primary = Theme("TextFillColorPrimaryBrush");
        var title = painter.Text("−" + Duration(data.Now - at), Theme("TextFillColorSecondaryBrush"));
        var rows = points.Select(p => (p.Series.Slot, Text: painter.Text($"{Format.Sensor(data.Kind, p.Series.Y[p.Index])}  {p.Series.Name}", primary))).ToList();
        var width = Math.Max(title.Width, rows.Max(r => r.Text.Width + 16)) + 20;
        var height = title.Height + rows.Sum(r => r.Text.Height + 4) + 16;
        var left = line + 12 + width > plot.Right ? Math.Max(plot.X, line - 12 - width) : line + 12;

        dc.DrawRoundedRectangle(surface, new Pen(Theme("ControlStrokeColorDefaultBrush"), 1), new Rect(left, plot.Y, width, height), 4, 4);
        dc.DrawText(title, new Point(left + 10, plot.Y + 8));
        var top = plot.Y + 8 + title.Height + 4;
        foreach (var (slot, text) in rows)
        {
            dc.DrawRoundedRectangle(ChartPalette.Brush(slot), null, new Rect(left + 10, top + text.Height / 2 - 1.5, 10, 3), 1.5, 1.5);
            dc.DrawText(text, new Point(left + 26, top));
            top += text.Height + 4;
        }
    }

    private static int Nearest(double[] x, double seconds)
    {
        if (x.Length == 0)
            return -1;

        var index = Array.BinarySearch(x, seconds);
        if (index >= 0)
            return index;

        var next = ~index;
        if (next == 0)
            return 0;
        return next == x.Length || seconds - x[next - 1] < x[next] - seconds ? next - 1 : next;
    }

    private static string Duration(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, Math.Round(seconds)));
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min"
            : time.TotalMinutes >= 1 ? time.Seconds == 0 ? $"{time.Minutes} min" : $"{time.Minutes} min {time.Seconds} s"
            : $"{time.Seconds} s";
    }

    private Brush Theme(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;
}
