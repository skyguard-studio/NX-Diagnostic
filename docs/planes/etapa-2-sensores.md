# Etapa 2: sensores, estadísticas y gráficos (sin driver)

**Goal:** Leer sensores cada 2 segundos sin frenar la PC ni la ventana, y mostrar valor actual, mínimo, promedio, máximo y gráficos.

**Architecture:** Fuentes de sensores exponen dispositivos; un único hilo los lee y escribe en `SensorSession`. La interfaz consulta la sesión con un temporizador y solo dibuja la pantalla visible.

**Tech Stack:** LibreHardwareMonitorLib 0.9.6, gráficos propios en WPF, más lo de la etapa 1.

**Spec:** `docs/diseno.md` (secciones 6, 7 y 8)

## Global Constraints

- Intervalo 2 s; salud y temperatura de discos cada 60 s.
- Un solo lector. Si una lectura tarda más que el intervalo, se saltea el turno.
- 5 fallos seguidos de un dispositivo = pausa de 5 minutos. 10 s sin respuesta = aviso.
- 2 h de historial completo y luego promedios por minuto hasta 24 h, en memoria.
- Nunca se usa `IControl` de LibreHardwareMonitor; una prueba lo comprueba.
- Meta: menos de 2 % de CPU y 250 MB.

## Hallazgos medidos en la PC de desarrollo

- **Sin driver, LibreHardwareMonitor devuelve datos falsos de CPU:** 1,55 V en todos los núcleos, 0 °C, −10 °C, 0 W y 0 MHz. Regla: si ninguna temperatura del procesador es válida, solo se aceptan sus sensores de uso.
- Sin administrador no entrega discos. La actividad se lee con `IOCTL_DISK_PERFORMANCE`, que no lo requiere.
- Lista 40 adaptadores de red, casi todos filtros virtuales. Se leen solo los físicos, con la API de red de .NET.
- El `.exe` comprimido usa 239 MB de memoria; sin comprimir, 140 MB (132 MB de archivo en lugar de 61). Se publica sin comprimir.

## Review Focus

1. Valor falso o imposible (0 °C, NaN, −1 FPS) → no entra en las estadísticas (tarea 1).
2. PC suspendida → corte en el gráfico, sin sumar ese tiempo (tarea 1).
3. Dispositivo desconectado o que falla → se pausa, el resto sigue (tarea 2).
4. Lectura trabada → aviso, sin segundo hilo, y la ventana cierra igual (tarea 2).
5. Contador de red o disco que retrocede → sin picos absurdos (tarea 3).

### Task 1: Sesión (`src/NXDiagnostic.Core/Sensors/`)

```csharp
enum HardwareKind { Cpu, Motherboard, Memory, Gpu, Disk, Network, Battery, Other }
enum SensorKind { Temperature, Load, Clock, Voltage, Current, Power, Fan, Control, Data, Throughput, Level, Factor, Energy, Other }
record SensorInfo(string Id, string DeviceId, string DeviceName, HardwareKind Hardware, SensorKind Kind, string Name);
readonly record struct SensorReading(SensorInfo Info, double? Value);
static class ReadingFilter { static IReadOnlyList<SensorReading> Apply(IReadOnlyList<SensorReading> device); }
class SeriesHistory { void Add(double seconds, double value); void AddGap(double seconds); (double[] X, double[] Y) Range(double fromSeconds); }
record SensorSnapshot(SensorInfo Info, double? Current, double Min, double Max, double Average, long Count);
class SensorSession(TimeProvider) { void Record(IReadOnlyList<SensorReading>); void BeginTick(TimeSpan interval); IReadOnlyList<SensorSnapshot> Snapshot(); History(id, window); TimeSpan Active; void Reset(); }
```

Unidades: °C, %, MHz, V, A, W, RPM, bytes, bytes/s.

- [ ] Pruebas: filtro (Review Focus 1), min/máx/promedio, valor ausente conserva estadísticas, reinicio, corte por suspensión, historial a las 3 h y a las 30 h.
- [ ] Implementar; `dotnet test` pasa.

### Task 2: Lector (`SensorMonitor.cs`)

```csharp
interface ISensorDevice { string Id { get; } TimeSpan MinimumInterval { get; } IReadOnlyList<SensorReading> Read(); }
interface ISensorSource : IDisposable { IReadOnlyList<ISensorDevice> Open(); }
class SensorMonitor(IEnumerable<ISensorSource>, SensorSession, TimeSpan interval, TimeProvider, Action<string, Exception>? onError) : IDisposable { void Start(); MonitorState State; }
enum MonitorState { Starting, Running, Stalled }
```

- [ ] Pruebas: fuente que no abre, pausa tras 5 fallos y regreso, dispositivo lento respeta su intervalo, lectura trabada = `Stalled`, `Dispose` no bloquea.
- [ ] Implementar; `dotnet test` pasa.

### Task 3: Fuentes reales (`src/NXDiagnostic.Hardware/Sensors/`)

`LibreHardwareSource` (CPU, GPU, RAM, placa, batería y salud de discos), `DiskActivitySource`, `NetworkActivitySource`, `RateCounter`.

- [ ] Pruebas: `RateCounter` ante retrocesos, conversión de unidades, ausencia de `IControl` en el código.
- [ ] Implementar; `dotnet test` pasa.

### Task 4: Pantallas

Menú Resumen, Hardware y Sensores. Pie con duración, reinicio y consumo propio. `ShellViewModel`, `SummaryViewModel`, `SensorsViewModel`; `HardwareViewModel` es el `MainViewModel` de la etapa 1.

- [ ] Resumen: tarjetas de CPU, GPU, RAM, discos y red; un gráfico de uso y otro de temperatura, últimos 10 minutos. Aviso si falta la temperatura de CPU.
- [ ] Sensores: tabla agrupada por componente, buscador, gráfico de los sensores elegidos (hasta 4 y de la misma unidad).
- [ ] Minimizada, la ventana no redibuja.

### Task 5: Comprobación real

- [ ] Publicar, recorrer pantallas, capturas en tema claro y oscuro, comparar uso y temperatura con otra lectura de Windows.
- [ ] Medir CPU y memoria. La medición de 30 minutos de la spec queda para la etapa 5.
