using CommunityToolkit.Mvvm.ComponentModel;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

public sealed record ItemViewModel(string Label, string Value, bool IsMissing);

public sealed record GroupViewModel(string? Title, IReadOnlyList<ItemViewModel> Items);

public sealed partial class SectionViewModel(SectionKind kind) : ObservableObject
{
    [ObservableProperty]
    public partial bool IsLoading { get; private set; } = true;

    [ObservableProperty]
    public partial bool HasProblem { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; } = Strings.Loading;

    [ObservableProperty]
    public partial IReadOnlyList<GroupViewModel> Groups { get; private set; } = [];

    /// <summary>Null until it has been read.</summary>
    public InventorySection? Section { get; private set; }

    public SectionKind Kind => kind;

    public string Title => Strings.ResourceManager.GetString($"Section_{kind}", Strings.Culture) ?? kind.ToString();

    public SymbolRegular Icon => kind switch
    {
        SectionKind.System => SymbolRegular.Desktop24,
        SectionKind.Cpu => SymbolRegular.DeveloperBoard24,
        SectionKind.Motherboard => SymbolRegular.Board24,
        SectionKind.Memory => SymbolRegular.Ram20,
        SectionKind.Gpu => SymbolRegular.VideoClip24,
        SectionKind.Monitors => SymbolRegular.DesktopFlow24,
        SectionKind.Disks => SymbolRegular.HardDrive20,
        SectionKind.Network => SymbolRegular.NetworkAdapter16,
        SectionKind.Battery => SymbolRegular.Battery524,
        _ => SymbolRegular.Window24,
    };

    public void Update(InventorySection section)
    {
        Section = section;
        Groups =
        [
            .. section.Groups.Select(g => new GroupViewModel(g.Title,
                [.. g.Items.Select(i => new ItemViewModel(i.Label, i.Value ?? Strings.NotAvailable, i.Value is null))])),
        ];
        Message = section.Message;
        HasProblem = section.Status is SectionStatus.Failed or SectionStatus.TimedOut;
        IsLoading = false;
    }
}
