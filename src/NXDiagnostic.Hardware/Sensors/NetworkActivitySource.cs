using System.Net.NetworkInformation;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Sensors;

/// <summary>Speed of each physical network adapter. Only counts bytes; never looks at the traffic.</summary>
public sealed class NetworkActivitySource(IWmiReader wmi, TimeProvider time) : ISensorSource
{
    public IReadOnlyList<ISensorDevice> Open()
    {
        var physical = wmi.Query(WmiScope.StandardCim, "MSFT_NetAdapter", "InterfaceGuid", "HardwareInterface")
            .Where(a => a.Bool("HardwareInterface") == true)
            .Select(a => a.Text("InterfaceGuid"))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return [.. NetworkInterface.GetAllNetworkInterfaces().Where(n => physical.Contains(n.Id)).Select(n => new Device(n, time))];
    }

    public void Dispose()
    {
    }

    private sealed class Device : ISensorDevice
    {
        private readonly NetworkInterface _adapter;
        private readonly TimeProvider _time;
        private readonly long _start;
        private readonly SensorInfo _download, _upload;
        private readonly RateCounter _downloadRate = new(), _uploadRate = new();

        public Device(NetworkInterface adapter, TimeProvider time)
        {
            _adapter = adapter;
            _time = time;
            _start = time.GetTimestamp();
            Id = $"/net/{adapter.Id}";
            _download = new SensorInfo($"{Id}/down", Id, adapter.Description, HardwareKind.Network, SensorKind.Throughput, Strings.Sensor_Download, SensorRole.Download);
            _upload = new SensorInfo($"{Id}/up", Id, adapter.Description, HardwareKind.Network, SensorKind.Throughput, Strings.Sensor_Upload, SensorRole.Upload);
        }

        public string Id { get; }

        public TimeSpan MinimumInterval => TimeSpan.Zero;

        public IReadOnlyList<SensorReading> Read()
        {
            var statistics = _adapter.GetIPStatistics();
            var seconds = _time.GetElapsedTime(_start).TotalSeconds;
            return
            [
                new SensorReading(_download, _downloadRate.Next((ulong)statistics.BytesReceived, seconds)),
                new SensorReading(_upload, _uploadRate.Next((ulong)statistics.BytesSent, seconds)),
            ];
        }
    }
}
