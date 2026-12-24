using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

public sealed partial class HardwareViewModel : ObservableObject, IPage
{
    private readonly InventoryCollector _collector;

    public HardwareViewModel(InventoryCollector collector)
    {
        _collector = collector;
        Sections = [.. collector.Kinds.Select(kind => new SectionViewModel(kind))];
        SelectedSection = Sections.FirstOrDefault();
    }

    public string Title => Strings.Page_Hardware;

    public SymbolRegular Icon => SymbolRegular.Desktop24;

    public IReadOnlyList<SectionViewModel> Sections { get; }

    /// <summary>What has been read so far, in the order of the page.</summary>
    public IReadOnlyList<InventorySection> Inventory => [.. Sections.Select(s => s.Section).OfType<InventorySection>()];

    [ObservableProperty]
    public partial SectionViewModel? SelectedSection { get; set; }

    public void Update(SensorSession session)
    {
        // The inventory only changes when the user asks for it.
    }

    /// <summary>Reads the inventory unless it is already there, and waits for a reading in progress.</summary>
    public Task WhenLoadedAsync()
    {
        if (RefreshCommand.ExecutionTask is not { } task || task.IsCanceled || task.IsFaulted)
            return RefreshCommand.ExecuteAsync(null);
        return task;
    }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken ct)
    {
        // Each section shows up as soon as it is ready; Progress brings it back to the window's thread.
        var progress = new Progress<InventorySection>(Apply);
        foreach (var section in await _collector.CollectAsync(progress, ct))
            Apply(section);
    }

    private void Apply(InventorySection section) => Sections.First(s => s.Kind == section.Kind).Update(section);
}
