using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using NXDiagnostic.App.Controls;
using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

/// <summary>One component's part of the list. It can be collapsed to its heading.</summary>
public sealed partial class SensorGroupViewModel(string name) : ObservableObject
{
    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    public string Name => name;

    /// <summary>What screen readers say for the whole group.</summary>
    public override string ToString() => name;
}

public sealed partial class SensorRowViewModel(SensorInfo info, SensorGroupViewModel group, int order, Action<SensorRowViewModel> chartToggled) : ObservableObject
{
    [ObservableProperty]
    public partial string Current { get; private set; } = "";

    [ObservableProperty]
    public partial string Min { get; private set; } = "";

    [ObservableProperty]
    public partial string Average { get; private set; } = "";

    [ObservableProperty]
    public partial string Max { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsCharted { get; set; }

    /// <summary>Color of this sensor in the chart, or -1.</summary>
    [ObservableProperty]
    public partial int Slot { get; set; } = -1;

    public SensorInfo Info => info;

    public SensorGroupViewModel Group => group;

    /// <summary>Main values, such as the processor's total load, go first in their group.</summary>
    public bool IsDetail => info.Role == SensorRole.None;

    public int Order => order;

    public string KindName => Strings.ResourceManager.GetString($"Kind_{info.Kind}", Strings.Culture) ?? info.Kind.ToString();

    public void Update(SensorSnapshot sensor)
    {
        Current = sensor.Current is { } value ? Format.Sensor(info.Kind, value) : Strings.NotAvailable;
        Min = Format.Sensor(info.Kind, sensor.Min);
        Average = Format.Sensor(info.Kind, sensor.Average);
        Max = Format.Sensor(info.Kind, sensor.Max);
    }

    partial void OnIsChartedChanged(bool value) => chartToggled(this);
}

public sealed record WindowOption(string Name, TimeSpan? Length);

public sealed partial class SensorsViewModel : ObservableObject, IPage
{
    private readonly ObservableCollection<SensorRowViewModel> _rows = [];
    private readonly Dictionary<string, SensorRowViewModel> _byId = [];
    private readonly List<SensorRowViewModel> _charted = [];
    private readonly Dictionary<string, SensorGroupViewModel> _groups = [];
    private List<SensorGroupViewModel>? _collapsedBeforeSearch;
    private SensorSession? _session;

    public SensorsViewModel()
    {
        Rows = CollectionViewSource.GetDefaultView(_rows);
        Rows.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
        Rows.SortDescriptions.Add(new SortDescription("Info.Hardware", ListSortDirection.Ascending));
        Rows.SortDescriptions.Add(new SortDescription("Info.DeviceId", ListSortDirection.Ascending));
        Rows.SortDescriptions.Add(new SortDescription("Info.Kind", ListSortDirection.Ascending));
        Rows.SortDescriptions.Add(new SortDescription("IsDetail", ListSortDirection.Ascending));
        Rows.SortDescriptions.Add(new SortDescription("Order", ListSortDirection.Ascending));
        Rows.Filter = item => Matches((SensorRowViewModel)item);
        Window = Windows[0];
    }

    public string Title => Strings.Page_Sensors;

    public SymbolRegular Icon => SymbolRegular.DataTrending24;

    public ICollectionView Rows { get; }

    public IReadOnlyList<WindowOption> Windows { get; } =
    [
        new(Strings.Window10Minutes, TimeSpan.FromMinutes(10)),
        new(Strings.Window1Hour, TimeSpan.FromHours(1)),
        new(Strings.WindowAll, null),
    ];

    [ObservableProperty]
    public partial WindowOption Window { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial ChartData? Chart { get; private set; }

    public void Update(SensorSession session)
    {
        _session = session;
        foreach (var sensor in session.Snapshot())
        {
            if (!_byId.TryGetValue(sensor.Info.Id, out var row))
            {
                if (!_groups.TryGetValue(sensor.Info.DeviceId, out var group))
                    _groups[sensor.Info.DeviceId] = group = new SensorGroupViewModel(sensor.Info.DeviceName);
                _byId[sensor.Info.Id] = row = new SensorRowViewModel(sensor.Info, group, _rows.Count, OnChartToggled);
                row.Update(sensor);
                _rows.Add(row);
                if (_charted.Count == 0 && sensor.Info is { Hardware: HardwareKind.Cpu, Role: SensorRole.TotalLoad })
                    row.IsCharted = true;
            }

            row.Update(sensor);
        }

        UpdateChart();
    }

    partial void OnSearchChanged(string value)
    {
        // Matches must be visible while searching; afterwards the list goes back to how it was.
        if (string.IsNullOrWhiteSpace(value))
        {
            _collapsedBeforeSearch?.ForEach(g => g.IsExpanded = false);
            _collapsedBeforeSearch = null;
        }
        else if (_collapsedBeforeSearch is null)
        {
            _collapsedBeforeSearch = [.. _groups.Values.Where(g => !g.IsExpanded)];
            _collapsedBeforeSearch.ForEach(g => g.IsExpanded = true);
        }

        Rows.Refresh();
    }

    partial void OnWindowChanged(WindowOption value) => UpdateChart();

    private bool Matches(SensorRowViewModel row)
    {
        var text = $"{row.Info.DeviceName} {row.Info.Name} {row.KindName}";
        return Search.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => text.Contains(word, StringComparison.CurrentCultureIgnoreCase));
    }

    private void OnChartToggled(SensorRowViewModel row)
    {
        if (!row.IsCharted)
        {
            _charted.Remove(row);
            row.Slot = -1;
        }
        else
        {
            // One axis means one unit: a different measure starts a new selection. A fifth sensor replaces the oldest.
            foreach (var other in _charted.Where(r => r.Info.Kind != row.Info.Kind).ToList())
                other.IsCharted = false;
            if (_charted.Count == ChartPalette.Slots)
                _charted[0].IsCharted = false;

            row.Slot = Enumerable.Range(0, ChartPalette.Slots).First(slot => _charted.All(r => r.Slot != slot));
            _charted.Add(row);
        }

        UpdateChart();
    }

    private void UpdateChart()
    {
        if (_session is null)
            return;

        if (_charted.Count == 0)
        {
            Chart = null;
            return;
        }

        var window = Window.Length ?? TimeSpan.FromSeconds(Math.Max(60, _session.Now));
        Chart = new ChartData(_charted[0].Info.Kind, _session.Now, window.TotalSeconds,
        [
            .. _charted.OrderBy(r => r.Slot).Select(r =>
            {
                var (x, y) = _session.History(r.Info.Id, window);
                return new ChartSeries($"{r.Info.Name} · {r.Info.DeviceName}", r.Slot, r.Current, x, y);
            }),
        ]);
    }
}
