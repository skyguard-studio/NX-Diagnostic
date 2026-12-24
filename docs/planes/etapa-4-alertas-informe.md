# Etapa 4: alertas e informe en PDF y Word

**Goal:** Que el técnico vea qué está fuera de límite y entregue una ficha técnica en PDF o Word.

**Architecture:** `Core` evalúa las alertas y arma el contenido del informe como una lista de bloques. `Reports` convierte esos bloques en PDF o Word. `App` dibuja los gráficos, pide los datos y guarda el archivo.

**Tech Stack:** lo anterior más PDFsharp-MigraDoc 6.2.4 (exacta) y DocumentFormat.OpenXml 3.5.1.

**Spec:** `docs/diseno.md` (secciones 9 y 10)

## Global Constraints

- MigraDoc queda fijada en `[6.2.4]`: desde la 6.5.0 es AGPL.
- MigraDoc arrastra System.Security.Cryptography.Pkcs 8.0.1, con vulnerabilidades conocidas: se fuerza una versión corregida.
- Nunca se afirma que el equipo está "en buen estado". Lo no evaluado siempre se muestra con su motivo.
- Con la casilla activada no aparece ningún dato marcado `IsSensitive`, ni en el contenido ni en el nombre del archivo.
- PDF y Word salen de los mismos bloques, en A4.

## Decisiones

- Una alerta queda en el informe aunque el valor ya haya bajado. Por eso cada sensor recuerda su mayor valor **sostenido**: el mínimo de 3 lecturas seguidas o, para la RAM, el promedio de 5 minutos.
- Los sectores reasignados y pendientes solo se evalúan en discos mecánicos: en los SSD ese dato cambia de significado según el fabricante. Para los SSD se usa el desgaste.
- "El disco se declara en falla" es el estado que informa Windows, que no requiere administrador.
- Los pendrives y tarjetas no se evalúan.

## Review Focus

1. Pico de una sola lectura → no genera alerta (tarea 1).
2. Falta un sensor → "no evaluado" con motivo, nunca "sin problema" (tarea 1).
3. Archivo abierto en Word o carpeta protegida → muestra el motivo y permite elegir otra ubicación (tarea 3).
4. Observaciones pegadas con caracteres de control → el Word se genera válido (tarea 2).
5. Exportar mientras el inventario todavía carga → espera, no entrega una ficha vacía (tarea 3).

### Task 1: Alertas (`Core/Alerts/`, `Core/Sensors/SustainedValue.cs`, `Hardware/StorageStatusReader.cs`)

```csharp
record SensorSnapshot(..., double? Sustained = null, double? SustainedNow = null);
record AccessState(bool SafeMode, bool Elevated, DriverStatus Driver);
record StorageStatus(IReadOnlyList<DiskStatus> Disks, VolumeStatus? SystemVolume);
record Assessment(IReadOnlyList<Alert> Alerts, IReadOnlyList<NotEvaluated> NotEvaluated) { AlertLevel? Worst; }
static class AlertEvaluator { static Assessment Evaluate(IReadOnlyList<SensorSnapshot>, StorageStatus?, AlertThresholds, AccessState); }
```

### Task 2: Contenido y archivos (`Core/Reports/`, `NXDiagnostic.Reports`)

```csharp
static class ReportBuilder { static ReportContent Build(ReportInput input); static string SuggestName(string computer, bool hide, DateTime date); }
static class PdfReportWriter { static byte[] Write(ReportContent content); }
static class WordReportWriter { static byte[] Write(ReportContent content); }
```

Pruebas: el Word pasa `OpenXmlValidator`; el PDF se vuelve a abrir; los datos personales no están; menos de 5 minutos avisa.

### Task 3: Pantallas

Tarjeta de alertas en Resumen y página Informe: cliente, técnico, orden, observaciones, logo, secciones y exportación. El técnico y el logo se recuerdan.

### Task 4: Comprobación

- [x] Exportar los dos formatos desde la app publicada y revisar cada página a la vista.
- [x] Abrir el Word con Microsoft Word sin avisos de reparación.
- [x] Medir CPU y memoria otra vez.
