# NX Diagnostic

Herramienta portable de **NX Computer** para diagnóstico técnico en Windows. Muestra el hardware en detalle, registra el rendimiento y los sensores, y exporta un informe en PDF o Word.

![Pantalla Resumen](docs/img/resumen.png)

## Qué hace

- **Hardware:** equipo, procesador, placa madre, BIOS, memoria por módulo, video, monitores, discos, red, batería y Windows.
- **Sensores:** valor actual, mínimo, máximo y promedio de cada uno, con gráficos.
- **Alertas:** temperaturas, estado y desgaste de discos, memoria y espacio libre. Los límites se pueden cambiar.
- **Informe:** ficha técnica, resumen de rendimiento, salud de los discos y datos que no se pudieron leer. Puede ocultar números de serie, direcciones de red y nombre del equipo.

Solo lee: nunca cambia ventiladores, voltajes ni frecuencias. No usa Internet; el enlace del pie abre el navegador si lo pulsás.

## Uso

1. Descargá el `.zip` de la última versión y descomprimilo, por ejemplo, en un pendrive.
2. Abrí `NXDiagnostic.exe`. No hace falta instalar nada.
3. Dejalo medir al menos 5 minutos antes de exportar el informe.

Requiere Windows 10 22H2 o Windows 11, de 64 bits. Como el programa no tiene firma digital, SmartScreen puede mostrar una advertencia. Para comprobar la descarga, compará su SHA-256 con el publicado:

```powershell
Get-FileHash .\NXDiagnostic.exe
```

Los informes se guardan en la carpeta `reportes`, junto al `.exe`. La configuración y el registro de errores también quedan ahí al lado.

## Qué se ve según los permisos

| Modo | Datos |
|---|---|
| Normal | Hardware, uso de procesador, memoria, discos y red; normalmente también la placa de video |
| Administrador | Se suman temperatura y desgaste de los discos |
| Administrador y driver PawnIO | Se suman temperaturas, voltajes y ventiladores del procesador y la placa madre |

[PawnIO](https://pawnio.eu/) es un driver firmado y de código abierto. Es opcional: se instala desde Ajustes, solo si lo confirmás, y se quita desde el mismo lugar.

Si el programa o la PC se cierran de golpe al leer sensores, el próximo inicio ofrece el modo seguro. También se puede abrir así:

```powershell
.\NXDiagnostic.exe --safe-mode
```

## Estado

Versión 0.9.4. Respecto de la 0.9.3 solo cambia la licencia. Probada en una PC de escritorio con AMD Ryzen 7 2700X, Radeon RX 580 y Windows 11. Incluye el modo administrador, y la instalación, el uso y la desinstalación de PawnIO.

Falta probar:

- Procesadores Intel, placas NVIDIA, notebooks y Windows 10.

## Compilar

Requiere el SDK de .NET 10 en Windows.

```powershell
dotnet test
```

```powershell
powershell -ExecutionPolicy Bypass -File scripts\release.ps1
```

El segundo comando corre las pruebas y deja en `artifacts\release` el `.zip` y su SHA-256.

| Carpeta | Contenido |
|---|---|
| `src/NXDiagnostic.Core` | Estadísticas, alertas y contenido del informe |
| `src/NXDiagnostic.Hardware` | Lectura de Windows, sensores y driver |
| `src/NXDiagnostic.Reports` | PDF y Word |
| `src/NXDiagnostic.App` | Interfaz |
| `docs` | Diseño y planes de cada etapa |

**No actualizar PDFsharp-MigraDoc sin revisar la licencia:** desde la 6.5.0 pasó de MIT a AGPL-3.0.

## Licencia

El programa se puede descargar y usar gratis, sin modificarlo, para uso personal o profesional. No se permite venderlo, modificarlo ni redistribuirlo. El código se publica solo para consulta (ver [LICENSE](LICENSE)).

© 2026 NX Computer. Todos los derechos reservados.

Los componentes de terceros y sus licencias están en [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

---

Creado por [Nicolas Carmona](https://github.com/Naxayy) en [Skyguard](https://skyguard.com.ar), para NX Computer.
