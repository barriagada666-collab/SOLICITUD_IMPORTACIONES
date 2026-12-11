# Auditoría Integral de Ingeniería, Seguridad, Rendimiento y Calidad — `v1.3.1`

**Fecha:** `11-12-2026`  
**Versión entregada:** `v1.3.1` (evolución sobre `v1.3.0 @ 69b033e` / `v1.2.1 @ ab5112e`)  
**Alcance:** Solución completa `SolicitudImportaciones.sln` (`.NET 11`, WinForms `PerMonitorV2`, SQLite WAL `v3` con esquema interno `v5`, migración OLE DB 32-bit `BDPañol.mdb`, exportadores Excel/PDF/Impresión GDI+, empaquetado Inno Setup 7 con ruta configurable `C:\Temp\SolicitudImportaciones\` + Portable).

---

## 1. Inventario Técnico Documentado

### 1.1 Plataforma, Compilación y Calidad Estática
- **SDK y Runtime:** `.NET 11` (`global.json` fijado en `11.0.100`, `rollForward: latestFeature`), binarios objetivo `net11.0` y `net11.0-windows` (`win-x64` self-contained).
- **Reglas estrictas de compilación (`Directory.Build.props`):**
  - `Nullable=enable`, `ImplicitUsings=enable`, `Deterministic=true`
  - `TreatWarningsAsErrors=true`, `WarningLevel=9999`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, `GenerateDocumentationFile=true`
- **Arquitectura modular (`6` proyectos compilables):**
  1. `src/SolicitudImportaciones.Domain` (`net11.0`, sin paquetes NuGet externos): Entidades (`ItemTransferenciaPedido`, `RepuestoItem`, `PedidoImportacion`, `Cotizacion`, `Usuario`, `PerfilRol`), `ImportacionCalculator` y `DomainNormalizer`.
  2. `src/SolicitudImportaciones.Application` (`net11.0`): `ImportacionesAppService`, `AuthSessionService`, `PasswordSecurity`, `DefaultRoleProfiles`, `SettingsDiagnosticsService` e interfaces de repositorio, migración y exportación.
  3. `src/SolicitudImportaciones.Infrastructure` (`net11.0`): `SqliteImportacionesRepository` (`WAL v3` / migración `v5`), `MdbMigrationService`, `ClosedXmlExportService`, `PdfExportService`, `AppSettingsStore`, `AppLogger`.
  4. `src/SolicitudImportaciones.Desktop` (`net11.0-windows`, `ApplicationHighDpiMode=PerMonitorV2`): `Program.cs`, `MainForm`, `TabControlBase` + **8 módulos funcionales**, **13 formularios/diálogos** (`AutoScaleMode.Dpi`), `DirectPrintService`, `ContextMenuHelper`, `NavigationBridge`, `AppTheme`, `IconFactory`.
  5. `tests/SolicitudImportaciones.Tests` (`net11.0-windows`): Suite xUnit (`2.9.3` / `xunit.runner.visualstudio 3.1.0` / `Microsoft.NET.Test.Sdk 17.13.0`).
  6. `installer/AssetBuilder` (`net11.0`): Generador GDI+ de iconos, wordmark y banners corporativos para **Inno Setup 7**.

### 1.2 Dependencias Verificadas
- `SolicitudImportaciones.Infrastructure`: `ClosedXML 0.105.1`, `iTextSharp.LGPLv2.Core 3.8.8`, `Microsoft.Data.Sqlite 11.0.0`, `System.Data.OleDb 11.0.0`. (`ExcelDataReader 3.9.0` fue eliminada en `v1.3.0`).
- `SolicitudImportaciones.Tests`: `Microsoft.NET.Test.Sdk 17.13.0`, `xunit 2.9.3`, `xunit.runner.visualstudio 3.1.0`, `coverlet.collector 6.0.4`.

### 1.3 Esquema de Base de Datos (`SQLite WAL v3`) y Puntos de Entrada CLI
- **Tablas activas:** `schema_migrations`, `role_profiles`, `usuarios`, `audit_log`, `import_history`, `plantas_config`, `item`, `costos_item`, `grupos`, `grupos_item`, `destino_item`, `destinos_item`, `cotizaciones`, `detalle_cotizacion` (PK `(id_cotizacion, posicion)`), `pedidos`, `detalle_pedido`, `item_recibidos`, `pedido_proforma` (más tablas heredadas `consultas_stock_item`/`items_consulta` conservadas en disco sin carga operativa para compatibilidad retrospectiva).
- **Puntos de entrada CLI (`Program.cs`):** `--probe-db`, `--verify-portable`, `--audit-mdb`, `--import-mdb`, `--capture-screenshots`, más arranque GUI (`SplashForm` -> `LoginDialog` -> `MainForm`).

---

## 2. Hallazgos Críticos, Altos y Medios Corregidos (`v1.2.2` – `v1.3.0`)

| ID | Severidad | Módulo / Archivo | Hallazgo y Causa Raíz | Solución Aplicada |
| :--- | :---: | :--- | :--- | :--- |
| **AUD-01** | Crítica | `SqliteImportacionesRepository.OrdersAndSecurity.cs` (`ApplyMdbBatchAsync`) | `INSERT OR REPLACE` en tablas padre disparaba `ON DELETE CASCADE` sobre tablas hijas existentes (`grupos_item`, `destinos_item`, `detalle_pedido`, `pedido_proforma`, `item_recibidos`). | Sustitución integral por `INSERT ... ON CONFLICT DO UPDATE SET ...` preservando integridad referencial e hijos activos. |
| **AUD-02** | Crítica | `SqliteImportacionesRepository.cs` (esquema `v4`) & `MdbMigrationService` | `detalle_cotizacion` colisionaba al repetir un ítem en la misma cotización y `pedido_proforma` no persistía completo al editar. | Migración a PK `(id_cotizacion, posicion)` + carga/persistencia íntegra de `pedido_proforma` en `GetPedidoCompletoAsync` y `SavePedidoAsync`. |
| **AUD-03** | Crítica | `SqliteImportacionesRepository.OrdersAndSecurity.cs` & `.Operations.cs` | Recepciones parciales multi-línea de un mismo `IdItem` aplicaban estado uniforme en vez de FIFO; consultas de pendientes filtraban `estado_recepcion` antes de `SUM()`. | Asignación FIFO ascendente por `posicion` en `RecalculateDetalleRecepcionEstadosTxAsync` y consultas con `HAVING MAX(...)`. |
| **AUD-04** | Alta | `ImportacionCalculator.cs` & `DomainNormalizer.cs` | Totales negativos sin clampeo ante descuentos mayores al subtotal; colisión al cruzar `1.000.000`; fechas cero Access sin normalizar y tasas legacy fuera de rango. | Clampeo en cero preservando descuentos explícitos, verificación iterativa en `BuildNextOrderId` y limpieza completa de fechas cero Access. |
| **AUD-05** | Alta | `SqliteImportacionesRepository.cs` & `.OrdersAndSecurity.cs` | `SqliteCacheMode.Shared` y `UPPER(...)` penalizaban consultas; correlativos sin transacción `Serializable`; riesgo de retirar perfiles del sistema o último `SeguridadAdmin`. | Cambio a `SqliteCacheMode.Private`, `PRAGMA synchronous = NORMAL`, índices `COLLATE NOCASE`, correlativos atómicos y salvaguardas RBAC. |
| **AUD-06** | Alta | `SqliteImportacionesRepository.OrdersAndSecurity.cs` & `AppSettingsStore.cs` | Bloqueo ante fuerza bruta no atómico bajo intentos simultáneos y buffers residuales de configuración. | Transacción `Serializable` para conteo de intentos en `VerifyLoginAsync` y limpieza atómica en persistencia. |
| **AUD-07** | Alta | `MdbMigrationService.cs` & `Program.cs` | Lectura síncrona simultánea de `StandardOutput`/`StandardError` en PowerShell 32-bit podía bloquear subproceso; loop con `DoEvents`/`Sleep` en `SplashForm` y falta de recuperación interactiva DB. | Lectura paralela (`ReadToEndAsync` + `Task.WhenAll`), arranque asíncrono en `SplashForm.Shown`, lazo interactivo con `ConfiguracionDbDialog` y rotación a 14 días en `AppLogger`. |
| **AUD-08** | Media | `TabControlBase.cs` & `MainForm.cs` & controles/diálogos | Sonda UNC bloqueante, reentrancia múltiple en botones async, pérdida de selección al recargar grillas y falta de `AutoScaleMode.Dpi` en diálogos. | `ResolveSafeInitialDirectoryAsync` (timeout 1200 ms), bloqueo seguro `_busyDepth`, exportación en segundo plano y `AutoScaleMode.Dpi` en los `13` formularios. |
| **AUD-09** | Media | `DirectPrintService.cs` & `AppTheme.cs` | Cursores de impresión sin reiniciar en `BeginPrint`, cabeceras huérfanas en páginas de totales y creación repetida de handles GDI+. | Reinicio automático en `doc.BeginPrint` para las 5 factorías GDI+, supresión de cabeceras huérfanas y caché singleton en `AppTheme`. |
| **AUD-10** | Media | **Solución Completa (`v1.3.0`)** | Código muerto y superficie innecesaria ligada al módulo eliminado **Consulta SAP P020 / SAP PRD** (`ConsultaSapTab`, `SapConexionDialog`, `SapStockExcelReader`, `SapGuiConnectorService`, `ExcelDataReader` y permiso `4`). | Eliminación integral de archivos/servicios/dependencias SAP y migración automática no destructiva **v5** que depura `role_profiles` manteniendo roles personalizados e información histórica intacta (`8` módulos, `12` permisos). |
| **AUD-11** | Alta | `PedidosGestionTab.cs` (**Informes y Moderación, `v1.3.0`**) | Al abrir `Informes y Moderación` o pulsar **Limpiar**, la casilla **Fechas** quedaba desactivada y la fecha inicial apuntaba a `-6 meses` en vez del **1° del mes en curso**, además de presentar títulos de columnas recortados (`Pla...`, `Líne...`, `Creado ...`) y anchos ajustados en selectores de fecha. | Inicialización y botón **Limpiar** fijados en `_chkFechas.Checked = true`, `_dtpDesde = new DateTime(hoy.Year, hoy.Month, 1)` y `_dtpHasta = DateTime.Today`; validación no bloqueante en edición manual; ensanchamiento de columnas (`Planta`, `Líneas`, `Creado Por`, `Fecha`) y selectores de fecha (`100 px`). |

---

## 3. Verificación Automatizada, Higiene Estática y Empaquetado (`11-12-2026`)

### 3.1 Resumen de Ejecución de Pruebas (`v1.3.1`)
- **Compilación `Debug` (`dotnet build -c Debug`):** `0` advertencias, `0` errores.
- **Compilación `Release` (`dotnet build -c Release`):** `0` advertencias, `0` errores (`TreatWarningsAsErrors=true`, `WarningLevel=9999`).
- **Suite xUnit `Debug`:** **41 / 41 pruebas aprobadas** (`0` fallos, `0` omitidas, duración: `25 s`).
- **Suite xUnit `Release` (`Build-Release.ps1`):** **41 / 41 pruebas aprobadas** (`0` fallos, `0` omitidas, duración: `25 s`).
  - Unitarias (`DomainAndSecurityTests.cs` [10] + `AuditRegressionDomainTests.cs` [10]): **20/20**
  - Integración (`SqliteAndExportsTests.cs` [5] + `AuditRegressionRepositoryAndImportTests.cs` [4]): **9/9**
  - Funcionales, Concurrencia y Benchmark (`WorkflowAndStressTests.cs` [3] + `AuditRegressionSecurityWorkflowTests.cs` [2]): **5/5**
  - Auditoría UI WinForms STA, DPI, RBAC, Menús Contextuales e Impresión GDI+ (`DesktopUiAuditTests.cs`): **7/7**

### 3.2 Verificaciones Estáticas de Higiene sobre `src/`
- Archivos fuente evaluados: **`47`** archivos `.cs` en `src/` (código escrito manualmente).
- Referencias residuales a `ConsultaStockSap` / `SapConexionDialog` / `SapStockExcelReader` / `SapGuiConnectorService` / `ExcelDataReader` / `P020`: **0**
- Bloques `catch` vacíos: **0**
- Llamadas bloqueantes en UI (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`): **0** (`Application.DoEvents` acotado exclusivamente al modo CLI `--capture-screenshots` en `Program.cs`)
- Formularios (`Forms/*.cs`) con `AutoScaleMode = AutoScaleMode.Dpi`: **13 / 13**

---

## 4. Riesgos Residuales y Supuestos
1. La migración en vivo desde archivos `.mdb`/`.accdb` reales mediante OLE DB depende de la disponibilidad de `Microsoft Access Database Engine` (`ACE.OLEDB.16.0` / `Jet.OLEDB.4.0` 32/64 bits) instalado únicamente en la estación donde se ejecute la importación puntual.
2. En equipos sin impresora configurada en Windows, `ShowPreviewDialog` / `PrintWithDialog` captura limpiamente `InvalidPrinterException` informando mediante alerta y bitácora sin provocar cierres inesperados.
