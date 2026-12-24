using CommunityToolkit.Mvvm.ComponentModel;
using NXDiagnostic.App.Controls;
using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

public sealed record CardViewModel(string Title, string Subtitle, string Primary, string Secondary);

public sealed partial class SummaryViewModel(SettingsViewModel? access = null, AlertsViewModel? alerts = null) : ObservableObject, IPage
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    [ObservableProperty]
    public partial IReadOnlyList<CardViewModel> Cards { get; private set; } = [];

    [ObservableProperty]
    public partial ChartData? Load { get; private set; }

    [ObservableProperty]
    public partial ChartData? Temperature { get; private set; }

    /// <summary>Source of the notice about missing sensors.</summary>
    public SettingsViewModel? Access => access;

    public AlertsViewModel? Alerts => alerts;

    public string Title => Strings.Page_Summary;

    public SymbolRegular Icon => SymbolRegular.Gauge24;

    public void Update(SensorSession session)
    {
        var sensors = session.Snapshot();
        var cards = sensors.Where(s => s.Info.Role != SensorRole.None)
            .GroupBy(s => s.Info.DeviceId)
            .OrderBy(g => g.First().Info.Hardware)
            .Select(g => Card(g.First().Info, g.ToDictionary(s => s.Info.Role)))
            .OfType<CardViewModel>()
            .ToList();
        if (!cards.SequenceEqual(Cards))
            Cards = cards;
        alerts?.Refresh();

        Load = SessionCharts.Load(session, sensors, Window);
        Temperature = SessionCharts.Temperature(session, sensors, Window);
    }

    private static CardViewModel? Card(SensorInfo device, Dictionary<SensorRole, SensorSnapshot> roles)
    {
        string Value(SensorRole role) =>
            roles.GetValueOrDefault(role) is { Current: { } value } sensor ? Format.Sensor(sensor.Info.Kind, value) : Strings.NotAvailable;

        switch (device.Hardware)
        {
            case HardwareKind.Cpu or HardwareKind.Gpu:
                var title = device.Hardware == HardwareKind.Cpu ? Strings.Section_Cpu : Strings.Section_Gpu;
                return new CardViewModel(title, device.DeviceName == title ? "" : device.DeviceName, Value(SensorRole.TotalLoad),
                    $"{Strings.Kind_Temperature}: {Value(SensorRole.MainTemperature)}");

            case HardwareKind.Memory:
                var used = roles.GetValueOrDefault(SensorRole.MemoryUsed)?.Current;
                var total = used + roles.GetValueOrDefault(SensorRole.MemoryAvailable)?.Current;
                return new CardViewModel(Strings.Section_Memory, "", Value(SensorRole.TotalLoad), used is { } u && total is { } t
                    ? string.Format(Strings.OfFormat, Format.Sensor(SensorKind.Data, u), Format.Sensor(SensorKind.Data, t))
                    : Strings.NotAvailable);

            case HardwareKind.Disk when roles.ContainsKey(SensorRole.TotalLoad):
                return new CardViewModel(Strings.Section_Disks, device.DeviceName, Value(SensorRole.TotalLoad),
                    string.Format(Strings.ReadWriteFormat, Value(SensorRole.DiskRead), Value(SensorRole.DiskWrite)));

            // An adapter that never moved a byte is just noise here; it is still on the sensors page.
            case HardwareKind.Network when roles.Values.Any(s => s.Max > 0):
                return new CardViewModel(Strings.Section_Network, device.DeviceName, Value(SensorRole.Download),
                    string.Format(Strings.UploadFormat, Value(SensorRole.Upload)));

            default:
                return null;
        }
    }
}
