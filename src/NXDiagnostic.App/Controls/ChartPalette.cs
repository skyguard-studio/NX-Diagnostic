using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace NXDiagnostic.App.Controls;

/// <summary>Four hues in a fixed order chosen to stay distinguishable with color blindness, one set for the screen and one for paper. The first is the company's violet.</summary>
public static class ChartPalette
{
    public const int Slots = 4;

    private static readonly SolidColorBrush[] Paper = Brushes("#6a2be0", "#e8641f", "#00a383", "#d99400");
    private static readonly SolidColorBrush[] Screen = Brushes("#8b5cf6", "#e76624", "#00a888", "#d28e05");

    public static SolidColorBrush Brush(int slot) => Screen[slot];

    public static SolidColorBrush PaperBrush(int slot) => Paper[slot];

    private static SolidColorBrush[] Brushes(params string[] colors) => Array.ConvertAll(colors, hex =>
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    });
}

public sealed class SlotToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is int and >= 0 and < ChartPalette.Slots and var slot ? ChartPalette.Brush(slot) : Brushes.Transparent;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
