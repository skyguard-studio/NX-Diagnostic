# Etapa 3: permisos, driver opcional y modo seguro

**Goal:** Que el técnico pueda habilitar y quitar los sensores avanzados con su permiso, y recuperarse si algo falla al iniciarlos.

**Architecture:** `Core` decide qué ofrecer (`AccessAdvisor`) y recuerda el estado de cada PC (`SettingsStore`, `StartupGuard`). `Hardware` verifica, instala y quita PawnIO. `App` pide permisos, muestra los diálogos y se reinicia.

**Tech Stack:** el de las etapas 1 y 2, más PawnIO 2.2.0 incluido como recurso.

**Spec:** `docs/diseno.md` (secciones 5 y 8)

## Global Constraints

- Nada se instala, actualiza ni quita sin confirmación. Windows nunca se reinicia solo.
- Antes de ejecutar el instalador: SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032` y firma digital válida.
- Se extrae a una carpeta donde solo Administradores y SYSTEM pueden escribir, y se borra al terminar.
- Un solo NXDiagnostic a la vez por PC.

## Hallazgos

- El instalador acepta `-install`, `-uninstall` y `-silent`; devuelve 0, 3010 (falta reiniciar) o un código de error de Windows.
- No se puede quitar mientras está en uso (error 0x425): hay que cerrar antes el lector de sensores.
- Desde una versión anterior a la 2.1 no actualiza: primero hay que quitarla.
- El `.exe` puede viajar en un pendrive: la configuración se guarda **por PC**, o una falla en una PC activaría el modo seguro en otra.

## Review Focus

1. Pendrive usado en varias PCs → cada una recuerda lo suyo (tarea 1).
2. Configuración dañada o carpeta de solo lectura → abre igual (tarea 1).
3. El usuario cancela el permiso de administrador → sigue abierto, sin error (tarea 3).
4. PawnIO ya estaba instalado por otro programa → no se ofrece quitarlo al cerrar (tarea 2).
5. Instalador alterado → no se ejecuta (tarea 2).

### Task 1: Decisiones y memoria (`src/NXDiagnostic.Core/Access/`, `Settings/`)

```csharp
enum DriverStatus { NotInstalled, Outdated, Installed }
enum AccessAdvice { None, SafeMode, EnableDriver, UpdateDriver, RunAsAdministrator, DriverWithoutData }
static class AccessAdvisor { static AccessAdvice Evaluate(bool safeMode, bool elevated, DriverStatus driver, bool sensorsReady, bool hasCpuTemperature); }
class SettingsStore(string path, string machineId, Action<string, Exception>? onError) { MachineState Machine { get; } void UpdateMachine(Func<MachineState, MachineState>); }
record MachineState(bool StartingSensors, bool DriverInstalledHere);
class StartupGuard(SettingsStore) { bool PreviousStartFailed; void Begin(); void Completed(); }
```

La marca de inicio se quita tras 20 s estables o al cerrar normalmente.

### Task 2: PawnIO (`src/NXDiagnostic.Hardware/Driver/`)

```csharp
enum DriverOutcome { Done, RestartRequired, Failed }
record DriverResult(DriverOutcome Outcome, int Code);
interface IDriverManager { Version? InstalledVersion { get; } DriverStatus Status { get; } DriverResult Install(); DriverResult Uninstall(); }
class PawnIoDriver(IRegistryReader registry) : IDriverManager
static class Authenticode { static bool IsTrusted(string path); }
```

### Task 3: Aplicación

`LaunchOptions` (`--safe-mode`, `--install-driver`, `--remove-driver`, `--wait-for <pid>`), aviso con botón en Resumen, página Ajustes con el estado y las acciones del driver, y pregunta al cerrar si NXDiagnostic instaló el driver.

En modo seguro no se carga LibreHardwareMonitor: uso de CPU y RAM salen de Windows (`WindowsLoadSource`).

### Task 4: Comprobación

- [ ] Sin instalar nada: pruebas, avisos, modo seguro tras un cierre forzado, segunda copia, verificación del instalador real.
- [ ] Con permiso explícito del usuario: instalar, comparar sensores, quitar.
