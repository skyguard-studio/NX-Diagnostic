using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Hardware;
using NXDiagnostic.Hardware.Native;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Tests;

internal sealed class FakeSystem : IWmiReader, IRegistryReader, ITpmReader
{
    private readonly Dictionary<string, List<WmiRow>> _classes = [];
    private readonly Dictionary<(string, string), object> _registry = [];
    private readonly HashSet<string> _broken = [];

    public TpmStatus Tpm { get; init; } = TpmStatus.Unknown;

    public List<string> Warnings { get; } = [];

    public SystemAccess Access => new(this, this, this, (what, _) => Warnings.Add(what));

    public FakeSystem With(string className, params (string Name, object? Value)[] values)
    {
        if (!_classes.TryGetValue(className, out var rows))
            _classes[className] = rows = [];
        rows.Add(new WmiRow(values.ToDictionary(v => v.Name, v => v.Value)));
        return this;
    }

    public FakeSystem WithRegistry(string key, string name, object value)
    {
        _registry[(key, name)] = value;
        return this;
    }

    public FakeSystem Broken(string className)
    {
        _broken.Add(className);
        return this;
    }

    public IReadOnlyList<WmiRow> Query(string scope, string className, params string[] properties) =>
        _broken.Contains(className) ? throw new InvalidOperationException(className) : _classes.GetValueOrDefault(className) ?? [];

    public object? LocalMachine(string subKey, string valueName) => _registry.GetValueOrDefault((subKey, valueName));

    public TpmStatus GetStatus() => Tpm;

    public InventorySection Read(SectionKind kind) =>
        InventoryProviders.Create(Access).Single(p => p.Kind == kind).Collect();
}

internal static class SectionExtensions
{
    public static InventoryItem Item(this InventorySection section, string label) =>
        section.Groups.SelectMany(g => g.Items).First(i => i.Label == label);
}
