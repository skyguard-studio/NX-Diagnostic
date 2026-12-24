# Etapa 1: ventana e inventario de hardware

**Goal:** Un programa que abre sin administrador y muestra el inventario detallado de la PC, sin bloquearse aunque una consulta falle o no responda.

**Architecture:** `Core` define el modelo del inventario y el recolector que aísla fallos. `Hardware` traduce WMI y registro a ese modelo mediante interfaces simulables. `App` (WPF) solo muestra el resultado.

**Tech Stack:** .NET 10, WPF, WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2, System.Management, xUnit.

**Spec:** `docs/diseno.md` (secciones 4, 6, 8, 11 y etapa 1 de la 13)

## Global Constraints

- Windows 10 22H2 y Windows 11, x64. Abre con permisos normales (`asInvoker`).
- Solo lectura. Sin Internet.
- Textos visibles en español, en `src/NXDiagnostic.Core/Resources/Strings.resx`; código en inglés.
- Ninguna lectura corre en el hilo de la ventana.
- Dato ausente: "No disponible". Nunca se inventa un valor.
- `Core` no depende de Windows. Números de serie y MAC se marcan como sensibles.
- Fuera de esta etapa: sensores, driver, alertas, informe, ajustes. El menú principal llega en la etapa 2; por ahora la barra lateral lista los componentes.

## Review Focus

1. Textos de relleno del fabricante ("Default string", "To be filled by O.E.M.") → "No disponible" (tarea 1).
2. Consulta que no responde → esa sección avisa y el resto se ve (tarea 1).
3. GPU con más de 4 GB → tamaño real del registro, no `AdapterRAM`, que es de 32 bits (tarea 2).
4. Fecha de BIOS → se lee en UTC para no mostrar el día anterior (tarea 2).
5. PC sin batería, sin monitor identificable o con campos nulos → texto claro, sin error (tarea 2).

### Task 1: Núcleo

**Files:** Create `NXDiagnostic.slnx`, `Directory.Build.props`, `.gitignore`, `src/NXDiagnostic.Core/{Inventory/*.cs,Formatting/*.cs,Resources/Strings.resx}`, `tests/NXDiagnostic.Tests/{InventoryCollectorTests,ValueCleanerTests,FormatTests}.cs`

**Interfaces — Produces:**

```csharp
enum SectionKind { System, Cpu, Motherboard, Memory, Gpu, Monitors, Disks, Network, Battery, Windows }
enum SectionStatus { Ok, Empty, Failed, TimedOut }
record InventoryItem(string Label, string? Value, bool IsSensitive = false);
record InventoryGroup(string? Title, IReadOnlyList<InventoryItem> Items);
record InventorySection(SectionKind Kind, SectionStatus Status, IReadOnlyList<InventoryGroup> Groups, string? Message = null);
interface IInventoryProvider { SectionKind Kind { get; } InventorySection Collect(); }
class InventoryCollector(IEnumerable<IInventoryProvider> providers, TimeSpan timeout, Action<SectionKind, Exception>? onError = null)
  { Task<IReadOnlyList<InventorySection>> CollectAsync(IProgress<InventorySection>? progress, CancellationToken ct); }
static class ValueCleaner { static string? Clean(string? raw); }
static class Format { string? Bytes(ulong?); string? DecimalBytes(ulong?); string? Megahertz(uint?); string? Date(DateTime?); string? YesNo(bool?); string? BitsPerSecond(ulong?); }
```

- [ ] Pruebas que fallan: `Clean` devuelve null para `Default string`, `To be filled by O.E.M.`, `System Serial Number`, `Unknown`, `00000000`, vacío; recorta espacios. `Bytes(17179869184)` = `16 GB`; `DecimalBytes(1000207286272)` = `1 TB`. Un proveedor que lanza excepción da `Failed`; uno trabado da `TimedOut` dentro del plazo; los demás dan `Ok`; el orden de salida es el de entrada.
- [ ] Implementar y correr `dotnet test`. Esperado: todo pasa.

### Task 2: Lectura del hardware

**Files:** Create `src/NXDiagnostic.Hardware/{Wmi/*.cs,Native/*.cs,Providers/*.cs,InventoryProviders.cs}`, `tests/NXDiagnostic.Tests/{FakeSystem,ProviderTests}.cs`

**Interfaces — Consumes:** tarea 1. **Produces:**

```csharp
interface IWmiReader { IReadOnlyList<WmiRow> Query(string scope, string className, params string[] properties); }
class WmiRow(IReadOnlyDictionary<string, object?> values) { string? Text(string); uint? UInt32(string); ulong? UInt64(string); bool? Bool(string); DateTime? DateUtc(string); string? CharArray(string); }
interface IRegistryReader { object? LocalMachine(string subKey, string valueName); }
interface ITpmReader { string? GetVersion(); }   // tbs.dll; no requiere administrador
static class InventoryProviders { static IReadOnlyList<IInventoryProvider> CreateDefault(); }
```

- [ ] Pruebas con lectores simulados que fallan primero: VRAM de 8 GB con `AdapterRAM` recortado; fecha DMTF `20250903000000.000000+000` = `03/09/2025`; módulos de RAM en dos canales, con velocidad actual y nombre del modelo; ranuras usadas `2 de 4`; sin batería = `Empty` con mensaje; monitor sin nombre; todos los proveedores con filas vacías no lanzan excepción; número de serie y MAC marcados sensibles.
- [ ] Implementar un proveedor por `SectionKind`. La VRAM sale de `HardwareInformation.qwMemorySize`, siguiendo `PNPDeviceID` → `Enum\...\Driver` → `Control\Class\...`.
- [ ] Correr `dotnet test`. Esperado: todo pasa.

### Task 3: Ventana

**Files:** Create `src/NXDiagnostic.App/{App.xaml,App.xaml.cs,app.manifest,Views/MainWindow.xaml(.cs),ViewModels/{MainViewModel,SectionViewModel}.cs,Services/FileLog.cs}`, `tests/NXDiagnostic.Tests/MainViewModelTests.cs`

**Interfaces — Consumes:** `InventoryCollector`, `InventoryProviders.CreateDefault()`. **Produces:** `MainViewModel(InventoryCollector collector)` con `Sections`, `SelectedSection`, `IsLoading`, `RefreshCommand`.

- [ ] Pruebas que fallan: al cargar, aparecen todas las secciones en orden y queda elegida la primera; al actualizar se conserva la elegida; valor nulo se muestra "No disponible".
- [ ] Implementar. Barra lateral con componentes, detalle a la derecha, botón "Actualizar", tema del sistema. `FileLog` escribe `NXDiagnostic.log` junto al `.exe`, máximo 1 MB, sin fallar si la carpeta es de solo lectura.
- [ ] Correr `dotnet test` y `dotnet build -warnaserror`. Esperado: sin errores ni advertencias.

### Task 4: Comprobación real

- [ ] Publicar: `dotnet publish src/NXDiagnostic.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`.
- [ ] Abrir el `.exe` sin administrador, capturar la ventana, recorrer las secciones y contrastar CPU, RAM, VRAM, BIOS y disco con las consultas directas de Windows.
- [ ] Anotar tamaño, tiempo de carga y memoria usada.
