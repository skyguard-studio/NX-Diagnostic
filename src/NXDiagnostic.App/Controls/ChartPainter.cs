using System.Globalization;
using System.Windows;
using System.Windows.Media;
using NXDiagnostic.Core.Formatting;

namespace NXDiagnostic.App.Controls;

/// <summary>Draws axes and lines the same way on screen and in the report.</summary>
public sealed class ChartPainter(Brush text, Brush grid, Func<int, Brush> color, double pixelsPerDip)
{
    public const double Left = 72, Right = 8, Top = 8, Bottom = 24;
    private const double FontSize = 12;

    /// <summary>Area for the lines inside <paramref name="area"/>, leaving room for the labels.</summary>
    public static Rect Plot(Rect area) => new(
        area.X + Left, area.Y + Top, Math.Max(0, area.Width - Left - Right), Math.Max(0, area.Height - Top - Bottom));

    public static bool HasData(ChartData? data) => data is not null && data.Series.Any(s => s.Y.Any(double.IsFinite));

    /// <returns>Where a moment and a value fall, to draw on top.</returns>
    public (Func<double, double> X, Func<double, double> Y) Draw(DrawingContext dc, ChartData data, Rect plot, string start, string end)
    {
        var scale = AxisScale.For(data.Kind, data.Series.SelectMany(s => s.Y));
        var from = data.Now - data.WindowSeconds;
        double X(double seconds) => plot.X + (seconds - from) / data.WindowSeconds * plot.Width;
        double Y(double value) => plot.Bottom - (value - scale.Min) / (scale.Max - scale.Min) * plot.Height;

        var line = new Pen(grid, 1);
        for (var value = scale.Min; value <= scale.Max + scale.Step / 2; value += scale.Step)
        {
            var y = Math.Round(Y(value)) + 0.5;
            dc.DrawLine(line, new Point(plot.X, y), new Point(plot.Right, y));
            var label = Text(Format.Sensor(data.Kind, value), text);
            dc.DrawText(label, new Point(plot.X - label.Width - 8, y - label.Height / 2));
        }

        dc.DrawText(Text(start, text), new Point(plot.X, plot.Bottom + 6));
        var last = Text(end, text);
        dc.DrawText(last, new Point(plot.Right - last.Width, plot.Bottom + 6));

        dc.PushClip(new RectangleGeometry(plot));
        foreach (var series in data.Series)
            DrawLine(dc, series, X, Y);
        dc.Pop();
        return (X, Y);
    }

    public FormattedText Text(string value, Brush brush) => new(
        value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), FontSize, brush, pixelsPerDip);

    private void DrawLine(DrawingContext dc, ChartSeries series, Func<double, double> x, Func<double, double> y)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            var drawing = false;
            for (var i = 0; i < series.X.Length; i++)
            {
                if (!double.IsFinite(series.Y[i]))
                {
                    drawing = false;
                    continue;
                }

                var point = new Point(x(series.X[i]), y(series.Y[i]));
                if (drawing)
                    context.LineTo(point, isStroked: true, isSmoothJoin: true);
                else
                    context.BeginFigure(point, isFilled: false, isClosed: false);
                drawing = true;
            }
        }

        geometry.Freeze();
        dc.DrawGeometry(null, new Pen(color(series.Slot), 2) { LineJoin = PenLineJoin.Round }, geometry);
    }
}
