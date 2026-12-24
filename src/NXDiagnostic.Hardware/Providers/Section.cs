using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;

namespace NXDiagnostic.Hardware.Providers;

internal static class Section
{
    public static InventorySection From(SectionKind kind, IReadOnlyList<InventoryGroup> groups, string? emptyMessage = null) =>
        groups.Count > 0
            ? new InventorySection(kind, SectionStatus.Ok, groups)
            : new InventorySection(kind, SectionStatus.Empty, [], emptyMessage ?? Strings.NothingDetected);

    public static InventoryItem Serial(string? value) => new(Strings.SerialNumber, value, IsSensitive: true);
}
