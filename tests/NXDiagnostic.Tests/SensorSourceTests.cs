using System.IO;
using System.Runtime.CompilerServices;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Hardware.Sensors;
using NXDiagnostic.Hardware.Wmi;
using LibreHardwareMonitor.Hardware;

namespace NXDiagnostic.Tests;

public class SensorSourceTests
{
    [Fact]
    public void Rate_ignores_the_first_value_and_counters_that_go_back()
    {
        var rate = new RateCounter();

        Assert.Null(rate.Next(1000, 0));
        Assert.Equal(500, rate.Next(2000, 2));
        Assert.Null(rate.Next(10, 4));
        Assert.Equal(45, rate.Next(100, 6));
        Assert.Null(rate.Next(200, 6));
    }

    [Fact]
    public void Units_become_bytes()
    {
        Assert.Equal((SensorKind.Data, 1073741824.0), LibreSensorMap.Unit(SensorType.Data));
        Assert.Equal((SensorKind.Data, 1048576.0), LibreSensorMap.Unit(SensorType.SmallData));
    }

    [Theory]
    [InlineData("Core (Tdie)", SensorRole.MainTemperature)]
    [InlineData("Core (Tctl/Tdie)", SensorRole.MainTemperature)]
    [InlineData("CPU Package", SensorRole.MainTemperature)]
    [InlineData("Core (Tctl)", SensorRole.None)]
    [InlineData("CPU Core #1 Distance to TjMax", SensorRole.None)]
    public void Main_processor_temperature(string name, SensorRole expected) =>
        Assert.Equal(expected, LibreSensorMap.Role(HardwareKind.Cpu, SensorKind.Temperature, name));

    [Theory]
    [InlineData("CPU Core #9", "Núcleo lógico 9")]
    [InlineData("CPU Core #2 Thread #1", "Núcleo 2, hilo 1")]
    [InlineData("CPU Total", "Total")]
    public void Processor_load_names(string name, string expected) =>
        Assert.Equal(expected, LibreSensorMap.Name(HardwareKind.Cpu, SensorKind.Load, name));

    [Theory]
    [InlineData(HardwareKind.Motherboard, SensorKind.Temperature, "Temperature #1", "Temperatura 1")]
    [InlineData(HardwareKind.Motherboard, SensorKind.Fan, "Fan #2", "Ventilador 2")]
    [InlineData(HardwareKind.Motherboard, SensorKind.Fan, "CPU Fan", "Ventilador del procesador")]
    [InlineData(HardwareKind.Motherboard, SensorKind.Fan, "System Fan #3", "Ventilador de gabinete 3")]
    [InlineData(HardwareKind.Motherboard, SensorKind.Voltage, "Vcore", "Vcore")]
    [InlineData(HardwareKind.Motherboard, SensorKind.Voltage, "+12V", "+12V")]
    [InlineData(HardwareKind.Cpu, SensorKind.Power, "Core #4 (SMU)", "Núcleo 4")]
    [InlineData(HardwareKind.Cpu, SensorKind.Power, "Package", "Procesador completo")]
    [InlineData(HardwareKind.Gpu, SensorKind.Fan, "GPU Fan", "Ventilador de la placa")]
    public void Common_names_are_translated(HardwareKind hardware, SensorKind kind, string name, string expected) =>
        Assert.Equal(expected, LibreSensorMap.Name(hardware, kind, name));

    /// <summary>The program promises never to change fans, voltages or clocks.</summary>
    [Fact]
    public void Source_code_never_touches_hardware_control()
    {
        var files = Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).ToList();

        Assert.NotEmpty(files);
        Assert.All(files, f =>
        {
            var code = File.ReadAllText(f);
            Assert.DoesNotContain("IControl", code);
            Assert.DoesNotContain("SetSoftware", code);
            Assert.DoesNotContain("SetDefault", code);
            Assert.DoesNotContain(".Control.", code);
        });
    }

    /// <summary>Reads this PC's own counters: every Windows PC has at least one disk.</summary>
    [Fact]
    public void Disk_activity_works_without_administrator_rights()
    {
        using var source = new DiskActivitySource(new WmiReader());
        var disk = source.Open()[0];
        disk.Read();
        Thread.Sleep(100);

        Assert.All(ReadingFilter.Apply(disk.Read()), r => Assert.NotNull(r.Value));
    }

    private static string Root([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));
}
