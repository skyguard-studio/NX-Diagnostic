using NXDiagnostic.App.ViewModels;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;

namespace NXDiagnostic.Tests;

public class HardwareViewModelTests
{
    private static HardwareViewModel Create(params FakeProvider[] providers) =>
        new(new InventoryCollector(providers, TimeSpan.FromSeconds(5)));

    [Fact]
    public async Task Loading_fills_sections_in_order_and_selects_the_first()
    {
        var vm = Create(new FakeProvider(SectionKind.Cpu, () => Thread.Sleep(50)), new FakeProvider(SectionKind.Gpu));
        Assert.All(vm.Sections, s => Assert.True(s.IsLoading));

        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Equal([SectionKind.Cpu, SectionKind.Gpu], vm.Sections.Select(s => s.Kind));
        Assert.Equal(SectionKind.Cpu, vm.SelectedSection!.Kind);
        Assert.All(vm.Sections, s => Assert.False(s.IsLoading));
        Assert.False(vm.RefreshCommand.IsRunning);
    }

    [Fact]
    public async Task Refreshing_keeps_the_selection()
    {
        var vm = Create(new FakeProvider(SectionKind.Cpu), new FakeProvider(SectionKind.Gpu));
        await vm.RefreshCommand.ExecuteAsync(null);
        vm.SelectedSection = vm.Sections[1];

        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Same(vm.Sections[1], vm.SelectedSection);
    }

    [Fact]
    public async Task Missing_values_and_failures_are_explained()
    {
        var vm = Create(new FakeProvider(SectionKind.Cpu), new FakeProvider(SectionKind.Gpu, () => throw new InvalidOperationException()));
        await vm.RefreshCommand.ExecuteAsync(null);

        var item = vm.Sections[0].Groups[0].Items[0];
        Assert.Equal(Strings.NotAvailable, item.Value);
        Assert.True(item.IsMissing);
        Assert.Equal(Strings.SectionFailed, vm.Sections[1].Message);
        Assert.True(vm.Sections[1].HasProblem);
    }
}
