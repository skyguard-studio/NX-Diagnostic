# NX Diagnostic: diseño de la versión 1

Fecha: 2026-12-23
Estado: aprobado e implementado

## 1. Para qué es

Aplicación de escritorio portable para uso técnico. Se ejecuta en una PC, muestra su hardware en detalle, registra rendimiento y sensores, y exporta un informe en PDF o Word con formato de ficha técnica y un resumen de rendimiento.

Uso supuesto: un técnico la lleva en un pendrive, diagnostica la PC de un cliente y le entrega el informe.

### Objetivos

- Inventario detallado del hardware y de Windows.
- Lectura de todos los sensores que la PC permita leer.
- Estadísticas de la sesión: actual, mínimo, máximo y promedio.
- Informe en PDF y en Word con el mismo contenido.
- No comprometer la estabilidad de la PC y consumir pocos recursos.
- Código listo para publicarse en GitHub.

### Fuera de la versión 1

- Pruebas de estrés y benchmarks.
- Control de ventiladores, voltajes u overclock.
- Monitoreo remoto, servicio de Windows, inicio automático o telemetría.
- Actualización automática.
- Historial de sesiones anteriores.
- Linux, macOS y Windows ARM64.

### Qué sería un fracaso

- Que el programa cuelgue o reinicie la PC de un cliente.
- Que el informe diga que todo está bien cuando faltaron sensores.
- Que un antivirus lo bloquee por incluir un driver vulnerable.
- Que instale algo sin permiso.

## 2. Enfoques considerados

### Acceso a los sensores

| Opción | A favor | En contra |
|---|---|---|
| **Driver opcional PawnIO (elegida)** | Abre sin instalar nada y puede llegar a todos los sensores | Instalarlo modifica la PC y pide administrador |
| Sin driver nunca | 100 % portable | En la mayoría de las PCs no hay temperatura de CPU |
| WinRing0 incluido | No requiere instalador | Es vulnerable y los antivirus lo marcan. Descartado |

### Tecnología

| Opción | A favor | En contra |
|---|---|---|
| **C#, .NET 10 y WPF (elegida)** | LibreHardwareMonitor se usa directo, en un solo proceso | Ejecutable grande porque incluye .NET |
| Tauri o Electron con un lector en C# | Interfaz web | Dos procesos y más consumo |
| Python | Desarrollo rápido | Empaquetado más propenso a falsos positivos y más lento |

## 3. Componentes

Versiones y licencias consultadas en NuGet y GitHub el 2026-12-23.

| Pieza | Versión | Licencia | Uso |
|---|---|---|---|
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0 | Sensores |
| PawnIO | 2.2.0 | GPL-2.0 o posterior, con excepción | Driver opcional |
| WPF-UI | 4.3.0 | MIT | Estilo visual |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | Estructura de pantallas |
| PDFsharp-MigraDoc | **6.2.4 exacta** | MIT | PDF |
| DocumentFormat.OpenXml | 3.5.1 | MIT | Word |

Los gráficos se dibujan con WPF, sin librería externa: evita sumar componentes nativos y reduce lo que se extrae a la carpeta temporal (cambio de la etapa 2).

El `.exe` se publica sin comprimir: pesa más del doble, pero usa unos 100 MB menos de memoria (medido en la etapa 2).

**MigraDoc no se actualiza sin revisar la licencia:** desde la 6.5.0 pasó a AGPL-3.0, que impondría condiciones a todo el proyecto.

El repositorio y cada versión publicada incluirán las licencias de terceros. Como el `.exe` lleva el instalador de PawnIO, también se publicará el código fuente de esa versión del driver o el acceso a él que exija la GPL; se revisa antes de la primera publicación. Licencia propia: todos los derechos reservados, a nombre de NX Computer.

## 4. Requisitos y formato

- Windows 10 22H2 y Windows 11, 64 bits.
- Un solo `NXDiagnostic.exe` que ya incluye .NET. Es portable, pero no deja cero rastros: al abrirse, .NET puede extraer librerías nativas a la carpeta temporal del usuario.
- La configuración va en `NXDiagnostic.config.json`, junto al `.exe`. Si la carpeta es de solo lectura, funciona sin guardar cambios.
- No usa Internet. El enlace a Skyguard abre el navegador solo si se pulsa.
- El programa se llama NX Diagnostic; en el código y los archivos, `NXDiagnostic`. El informe lleva el logo de NX Computer.
- Identidad de NX Computer: logo, violeta `#7B2CFE` sobre negro y paneles tipo vidrio. El tema es siempre oscuro. El pie dice "Desarrollado por Skyguard" y enlaza a https://skyguard.com.ar.
- Interfaz en español. Los textos quedan en archivos de recursos para sumar inglés después.
- Sin firma digital, SmartScreen puede advertir al abrirlo. El README lo explica y cada versión publica su SHA-256.

## 5. Permisos y driver

El programa abre con permisos normales y muestra lo que puede. Hay tres niveles:

| Nivel | Qué se ve |
|---|---|
| Normal | Inventario, uso de CPU, RAM, disco y red; normalmente GPU |
| Administrador | Se suma la salud de los discos |
| Administrador + PawnIO | Se suman CPU y placa madre: temperaturas, voltajes, ventiladores |

Un aviso indica el nivel actual, qué falta y el botón para pasar al siguiente.

### Instalar PawnIO

1. El técnico pulsa "Habilitar sensores avanzados".
2. Una ventana explica qué se instala, quién lo publica y cómo se quita. Nada avanza sin confirmación.
3. El instalador oficial 2.2.0 va dentro del `.exe`, porque la PC puede no tener Internet. Antes de ejecutarlo se verifican su firma digital y su SHA-256: `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`.
4. Se extrae a una carpeta donde solo un administrador puede escribir, se ejecuta y se borra.
5. NX Diagnostic se reinicia. Es necesario: LibreHardwareMonitor detecta el driver una sola vez por ejecución y no lo suelta hasta cerrarse. Por eso se instala y se quita desde una copia que nunca leyó sensores.

Si el instalador pide reiniciar Windows, se informa y nunca se reinicia solo. Si PawnIO ya estaba instalado, se usa. Si es anterior a la 2.0, se ofrece actualizarlo.

### Quitar PawnIO

Un botón ejecuta el desinstalador registrado en Windows. Si PawnIO ya estaba antes de usar NX Diagnostic, se advierte que otros programas, como FanControl, pueden necesitarlo. Al cerrar, si lo instaló NX Diagnostic, se pregunta si se quiere quitar.

## 6. Pantallas

```text
┌──────────────┬──────────────────────────────────────────────────┐
│ NX Diagnostic│ ⓘ Faltan sensores de CPU y placa   [Habilitar]   │
│              ├──────────────────────────────────────────────────┤
│ ▸ Resumen    │  CPU            GPU            RAM               │
│   Hardware   │  12 %  54 °C    3 %  41 °C     9,8 / 16 GB       │
│   Sensores   │                                                  │
│   Informe    │  Temperaturas · últimos 10 min                   │
│   Ajustes    │  ╭──────────────────────────────────────╮        │
│              │  │        ╱╲___╱╲____                   │        │
│              │  ╰──────────────────────────────────────╯        │
│              │  Alertas: ninguna · 2 datos no evaluados         │
├──────────────┴──────────────────────────────────────────────────┤
│ Sesión 00:14:32   [Reiniciar estadísticas]   Este programa: 0,8 % · 140 MB│
└─────────────────────────────────────────────────────────────────┘
```

Los números son ilustrativos.

- **Resumen:** CPU, GPU, RAM, discos, red, alertas y un gráfico.
- **Hardware:** equipo, CPU, placa madre, BIOS, RAM por módulo, GPU, monitores, discos y particiones, red, batería si hay, y Windows (versión, TPM, Secure Boot).
- **Sensores:** tabla por componente con actual, mínimo, máximo y promedio, buscador y gráfico de los sensores elegidos.
- **Informe:** secciones a incluir, logo y exportación a la carpeta `reportes`, junto al programa. No pide datos del cliente ni del técnico.
- **Ajustes:** intervalo, límites de alertas, permisos, driver y modo seguro. El logo se recuerda desde Informe.

## 7. Sesión y estadísticas

- La sesión empieza al abrir y se puede reiniciar con un botón.
- Intervalo de lectura: 2 segundos por defecto, configurable entre 1 y 10. La salud de los discos se lee cada 60 segundos.
- Las estadísticas se calculan sobre todas las lecturas válidas de la sesión.
- Para los gráficos se guardan 2 horas completas y luego promedios por minuto, hasta 24 horas.
- La sesión queda en memoria. Solo se escriben en disco la configuración (con la marca de inicio que usa el modo seguro), el registro de errores y lo que se exporte.
- Si la PC se suspende, el gráfico muestra un corte y ese tiempo no cuenta.

## 8. Estabilidad

- **Solo lectura:** el código propio nunca usa las funciones de control de LibreHardwareMonitor. Una prueba automática lo comprueba.
- **Un solo lector** en segundo plano. Si una lectura tarda más que el intervalo, se saltea el turno y no se acumulan.
- **Fallos aislados:** si un componente falla 5 veces seguidas, se pausa 5 minutos y se muestra "No disponible".
- **Lectura trabada:** a los 10 segundos sin respuesta se avisa. No se abre otro lector en paralelo.
- **Valores absurdos:** una temperatura de 0 °C o menos, o de más de 150 °C, se descarta.
- **Modo seguro:** si el programa se cerró de golpe al iniciar sensores, la próxima vez ofrece abrir sin sensores avanzados. También existe `--safe-mode`.
- **Registro:** `NXDiagnostic.log` junto al `.exe`, hasta 1 MB y sin números de serie.

Límite conocido: un fallo dentro de un driver puede afectar a Windows y ningún programa puede impedirlo por completo. Por eso PawnIO es opcional.

### Metas de consumo

Medidas en la PC de desarrollo (Ryzen 7 2700X, RX 580), con intervalo de 2 segundos y durante 30 minutos:

- Menos de 2 % de CPU total en promedio.
- Menos de 250 MB de memoria, sin crecimiento sostenido.
- Interfaz siempre fluida: ninguna lectura corre en el hilo de la ventana.

Minimizado, deja de dibujar gráficos y sigue registrando.

## 9. Alertas (valores propuestos, configurables)

| Dato | Advertencia | Crítico |
|---|---|---|
| Temperatura de CPU | 85 °C | 95 °C |
| Temperatura de GPU | 85 °C | 95 °C |
| SSD NVMe | 70 °C | 80 °C |
| SSD SATA | 60 °C | 70 °C |
| Disco mecánico | 50 °C | 60 °C |
| Desgaste de SSD | 80 % usado | 100 % usado |
| Sectores reasignados o pendientes (solo discos mecánicos) | Más de 0 | No aplica |
| Estado del disco según Windows | Advertencia | Con fallas |
| RAM en uso, promedio de 5 min | 90 % | No aplica |
| Espacio libre en el disco de Windows | Menos de 10 % | Menos de 5 % |

Los límites se cambian en Ajustes; si el informe usó otros, lo aclara. Las alertas de temperatura exigen 3 lecturas seguidas. Son valores generales: cada modelo tiene sus propios límites, y el informe lo aclara.

Resultado general: **Sin alertas**, **Con advertencias** o **Crítico**. Siempre se acompaña de los datos que no se pudieron evaluar. Nunca se afirma que el equipo está "en buen estado".

## 10. Informe

PDF y Word salen del mismo contenido, en A4:

1. Encabezado: logo de NX Computer (o el que se elija), título, nombre del equipo y fecha.
2. Resultado general y alertas.
3. Ficha técnica por componente.
4. Resumen de rendimiento: duración, tabla de mínimo, promedio y máximo, y gráficos de temperatura y uso.
5. Salud de los discos.
6. Datos no disponibles y motivo.
7. Pie: versión del programa y número de página.

- Una casilla oculta números de serie, direcciones MAC, nombre del equipo y usuario. Nunca se incluyen claves de producto.
- Si la sesión duró menos de 5 minutos, se avisa que el resumen es poco representativo.
- Nombre sugerido: `NXDiagnostic_<equipo>_<fecha>_<hora>`. Con la casilla activada, se omite el equipo.
- El Word es editable, con estilos y tablas reales, y no requiere tener Office para generarlo.
- Si no se puede guardar, se muestra el motivo y se puede elegir otra ubicación.

## 11. Organización del código

```text
src/NXDiagnostic.Core      modelos, estadísticas, alertas, contenido del informe
src/NXDiagnostic.Hardware  LibreHardwareMonitor, inventario de Windows, PawnIO
src/NXDiagnostic.Reports   generación de PDF y Word
src/NXDiagnostic.App       interfaz
tests/                     pruebas automáticas
```

`Core` no depende de Windows ni de las librerías de sensores. Los sensores entran por una interfaz con una versión simulada, que permite probar sin hardware real.

## 12. Verificación

- **Automática:** estadísticas, alertas, datos faltantes, sensores que fallan o se traban, ocultamiento de datos personales, y apertura de los PDF y Word generados.
- **En la PC de desarrollo:** los tres niveles de permisos, instalar y quitar PawnIO, consumo durante 30 minutos y comparación de lecturas con otra herramienta.
- **Pendiente de otros equipos:** Intel, NVIDIA y notebook. Hasta probarlos, el README los marcará como no verificados.

## 13. Etapas

Cada una termina con algo que se puede abrir y probar:

1. Base: ventana, inventario y pantalla Hardware.
2. Sensores: lector, estadísticas, pantallas Resumen y Sensores, sin driver.
3. PawnIO: permisos, instalación, desinstalación y modo seguro.
4. Alertas e informe en PDF y Word.
5. Ajustes, medición de consumo, `.exe` final, README y preparación para GitHub.

## 14. Queda a criterio de quien construye

Detalles visuales, nombres internos, consultas concretas de Windows para el inventario y disposición exacta del informe, siempre que se respete lo anterior.
