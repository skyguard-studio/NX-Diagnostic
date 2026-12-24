namespace NXDiagnostic.Core.Inventory;

public enum SectionKind { System, Cpu, Motherboard, Memory, Gpu, Monitors, Disks, Network, Battery, Windows }

public enum SectionStatus { Ok, Empty, Failed, TimedOut }

/// <param name="Value">Null means the PC did not report the value.</param>
/// <param name="IsSensitive">Identifies the machine or its owner; reports can hide it.</param>
public sealed record InventoryItem(string Label, string? Value, bool IsSensitive = false);

public sealed record InventoryGroup(string? Title, IReadOnlyList<InventoryItem> Items);

public sealed record InventorySection(
    SectionKind Kind,
    SectionStatus Status,
    IReadOnlyList<InventoryGroup> Groups,
    string? Message = null);

public interface IInventoryProvider
{
    SectionKind Kind { get; }

    InventorySection Collect();
}
