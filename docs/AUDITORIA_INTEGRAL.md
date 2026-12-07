# Auditoría Integral de Ingeniería, Seguridad, Rendimiento y Calidad — `v1.2.2`

**Fecha:** `07-12-2026`  
**Versión auditada y entregada:** `v1.2.2` (desde base `v1.2.1 @ ab5112e`)  
**Alcance:** Solución completa `SolicitudImportaciones.sln` (`.NET 11`, WinForms `PerMonitorV2`, SQLite WAL v4, migración OLE DB 32-bit `BDPañol.mdb`, importador SAP P020/ALV/CSV, exportadores Excel/PDF/Impresión GDI+, empaquetado Inno Setup 7 + Portable).

---

## 1. Inventario Técnico Documentado

### 1.1 Plataforma, Compilación y Calidad Estática
- **SDK y Runtime:** `.NET 11` (`global.json` fijado en `11.0.100`, `rollForward: latestFeature`), binarios objetivo `net11.0` y `net11.0-windows` (`win-x64` self-contained).
- **Reglas estrictas de compilación (`Directory.Build.props`):**
  - `Nullable=enable`, `ImplicitUsings=enable`, `Deterministic=true`
  - `TreatWarningsAsErrors=true`, `WarningLevel=9999`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, `GenerateDocumentationFile=true`
- **Arquitectura modular (`6` proyectos compilables):**
  1. `src/SolicitudImportaciones.Domain` (`net11.0`, sin paquetes NuGet externos): Entidades, enumeraciones, objetos de valor, `ImportacionCalculator` y `DomainNormalizer`.
  2. `src/SolicitudImportaciones.Application` (`net11.0`): `ImportacionesAppService`, `AuthSessionService`, `PasswordSecurity`, `DefaultRoleProfiles`, `SettingsDiagnosticsService` e interfaces de repositorio, importación, SAP GUI y exportación.
  3. `src/SolicitudImportaciones.Infrastructure` (`net11.0`): `SqliteImportacionesRepository` (`WAL v4`), `MdbMigrationService`, `SapStockExcelReader`, `SapGuiConnectorService`, `ClosedXmlExportService`, `PdfExportService`, `AppSettingsStore`, `AppLogger`.
  4. `src/SolicitudImportaciones.Desktop` (`net11.0-windows`, `ApplicationHighDpiMode=PerMonitorV2`): `Program.cs`, `MainForm`, `TabControlBase` + 9 módulos funcionales, 14 formularios/diálogos (`AutoScaleMode.Dpi`), `DirectPrintService`, `ContextMenuHelper`, `NavigationBridge`, `AppTheme`, `IconFactory`.
  5. `tests/SolicitudImportaciones.Tests` (`net11.0-windows`): Suite xUnit (`2.9.3` / `xunit.runner.visualstudio 3.1.0` / `Microsoft.NET.Test.Sdk 17.13.0`).
  6. `installer/AssetBuilder` (`net11.0`): Generador GDI+ de iconos, wordmark y banners corporativos para **Inno Setup 7**.

### 1.2 Dependencias Verificadas
- `SolicitudImportaciones.Infrastructure`: `ClosedXML 0.105.1`, `ExcelDataReader 3.9.0`, `iTextSharp.LGPLv2.Core 3.8.8`, `Microsoft.Data.Sqlite 11.0.0`, `System.Data.OleDb 11.0.0`.
- `SolicitudImportaciones.Tests`: `Microsoft.NET.Test.Sdk 17.13.0`, `xunit 2.9.3`, `xunit.runner.visualstudio 3.1.0`, `coverlet.collector 6.0.4`.
- **Dependencias muertas eliminadas en `v1.2.2`:** Se eliminó `Microsoft.Extensions.DependencyInjection` y el recurso embebido duplicado `cambiaso_emblem.png` de `SolicitudImportaciones.Desktop.csproj`, además de la clase sin llamadores `DoubleBufferedPanel` en `Controls/DoubleBufferedControls.cs`.

### 1.3 Esquema de Base de Datos y Puntos de Entrada
- **SQLite WAL `v4` (17 tablas aplicativas + `schema_version`):** `app_users`, `roles`, `audit_log`, `plantas_config`, `item`, `costos_item`, `grupos`, `grupos_item`, `destino_item`, `destinos_item`, `consultas_stock_item`, `items_consulta`, `cotizaciones`, `detalle_cotizacion` (PK compuesta `(id_cotizacion, posicion)`), `pedidos`, `detalle_pedido`, `item_recibidos`, `pedido_proforma`, `import_history`.
- **Puntos de entrada CLI (`Program.cs`):** `--probe-db`, `--verify-portable`, `--audit-mdb`, `--import-mdb`, `--capture-screenshots`, más arranque GUI (`SplashForm` -> `LoginDialog` -> `MainForm`).

---

## 2. Hallazgos Críticos, Altos, Medios y Bajos Corregidos

| ID | Severidad | Módulo / Archivo | Hallazgo y Causa Raíz | Solución Aplicada (`v1.2.2`) |
| :--- | :---: | :--- | :--- | :--- |
| **AUD-01** | Crítica | `SqliteImportacionesRepository.OrdersAndSecurity.cs` (`ApplyMdbBatchAsync`) | `INSERT OR REPLACE` en tablas padre (`item`, `grupos`, `destino_item`, `pedidos`) ejecutaba `DELETE + INSERT` interno disparando `ON DELETE CASCADE` sobre tablas hijas existentes (`grupos_item`, `destinos_item`, `detalle_pedido`, `pedido_proforma`, `item_recibidos`). | Sustitución integral por `INSERT ... ON CONFLICT DO UPDATE SET ...` preservando integridad referencial e hijos activos. |
| **AUD-02** | Crítica | `SqliteImportacionesRepository.cs` (`EnsureSchemaAsync` v4) & `MdbMigrationService` | `detalle_cotizacion` usaba PK `(id_cotizacion, id_item)` colisionando cuando una cotización repetía el mismo ítem con distinta descripción o destino; tampoco se cargaban filas de `pedido_proforma` en `GetPedidoCompletoAsync` ni se preservaban en `SavePedidoAsync`. | Migración no destructiva a esquema **v4** con PK `(id_cotizacion, posicion)` + índice por `id_item`; carga de `pedido_proforma` en `GetPedidoCompletoAsync` y persistencia en `SavePedidoAsync`. |
| **AUD-03** | Crítica | `SqliteImportacionesRepository.OrdersAndSecurity.cs` & `.Operations.cs` | Recepciones parciales con un mismo `IdItem` en dos posiciones distintas de una orden aplicaban `UPDATE ... WHERE id_pedido AND id_item` uniforme, marcando ambas líneas `Parcial`; además `GetPedidosPendientesPorItemAsync`, `GetTodosPendientesParaInformeAsync` y `GetItemsConsultaStockAsync` filtraban `dp.estado_recepcion IN ('pendiente','parcial')` antes de `SUM(dp.cantidad)`, restando el total recibido contra solo una porción solicitada. | Centralización en `RecalculateDetalleRecepcionEstadosTxAsync` con asignación FIFO ascendente por `posicion` (`Recibido`/`Parcial`/`Pendiente`) y transición de las 3 consultas SQL de pendientes a `GROUP BY (id_pedido, id_item)` con cláusula `HAVING MAX(CASE WHEN dp.estado_recepcion ... IN ('pendiente','parcial') ...)=1`. |
| **AUD-04** | Alta | `ImportacionCalculator.cs` & `DomainNormalizer.cs` | `CalcularTotales` podía omitir/revertir descuentos negativos si superaban ciertos límites o dejar totales negativos sin clampeo; `BuildNextOrderId` no manejaba colisiones al cruzar `1.000.000`; `CleanLegacySapOrder` dejaba fechas cero Access (`1899-12-30`, `30/12/1899`, etc.) y `NormalizeLegacyOrderRates` presentaba falsos positivos fuera del rango histórico `2013-2019`. | Clampeo de totales en cero preservando descuentos negativos explícitos, verificación iterativa anti-colisión en `BuildNextOrderId`, limpieza completa de fechas Access cero y acotamiento de `NormalizeLegacyOrderRates`. |
| **AUD-05** | Alta | `SqliteImportacionesRepository.cs` / `.Operations.cs` / `.OrdersAndSecurity.cs` | Caché `Shared` en cadena SQLite limitaba paralelismo; `PRAGMA synchronous = FULL` penalizaba escrituras WAL; expresiones `LOWER(...)`/`UPPER(...)` invalidaban índices; actualización no atómica del correlativo al guardar pedido paralelo; posibilidad de modificar/eliminar perfiles del sistema o retirar el último rol `SeguridadAdmin`. | Cambio a `SqliteCacheMode.Private` + `PRAGMA synchronous = NORMAL`; índices `COLLATE NOCASE` con predicados directos; generación atómica dentro de transacción `Serializable`; protección explícita de perfiles de sistema y bloqueo ante pérdida del último usuario con `SeguridadAdmin`. |
| **AUD-06** | Alta | `SqliteImportacionesRepository.OrdersAndSecurity.cs` (`VerifyLoginAsync`) & `SapGuiConnectorService.cs` & `AppSettingsStore.cs` | Bloqueo ante fuerza bruta no atómico bajo intentos simultáneos; uso de `Process.Start` con argumentos concatenados manualmente en lugar de `ArgumentList`; copias intermedias de secretos en `AppSettingsStore` y `SapGuiConnectorService`. | Contador atómico transaccional `Serializable` para `VerifyLoginAsync`; uso estricto de `ProcessStartInfo.ArgumentList` con saneamiento de parámetros; limpieza de buffers con `Array.Clear`/`CryptographicOperations.ZeroMemory` y persistencia atómica segura. |
| **AUD-07** | Alta | `SapStockExcelReader.cs` | Lectura `.csv` dependía de `Split(';')` sin soporte RFC-4180 para campos entrecomillados con delimitadores internos ni fallback de codificación `Windows-1252`; metadatos en celda adyacente sin `:` (`Usuario SAP` / `Fecha`) no se capturaban. | Parser CSV RFC-4180 completo (`SplitCsvLineRfc4180`), autodetección de separador (`;`, `,`, `\t`), fallback `UTF-8` estricto → `Windows-1252`, `FileShare.ReadWrite` y lectura de metadatos adyacentes con o sin `:`. |
| **AUD-08** | Alta | `MdbMigrationService.cs` & `Program.cs` | Lectura síncrona simultánea de `StandardOutput` y `StandardError` en PowerShell 32-bit podía bloquear el proceso ante volúmenes grandes de `.mdb`; `SplashForm` ejecutaba un bucle `Application.DoEvents() + Thread.Sleep`; errores fatales al abrir DB cerraban sin recuperación. | Lectura asíncrona en paralelo (`ReadToEndAsync` + `Task.WhenAll`); inicialización asíncrona directa en `SplashForm.Shown` (cero `DoEvents`/`Sleep`); lazo interactivo de recuperación con `ConfiguracionDbDialog` y recarga segura de runtime (`ReloadRuntimeRequested`) sin disponer repositorios en vivo; rotación automática a 14 días en `AppLogger`. |
| **AUD-09** | Media | `TabControlBase.cs` & `MainForm.cs` & 9 módulos + 14 diálogos | Llamadas síncronas `Directory.Exists(unc)` congelaban la UI cuando rutas UNC/SMB no respondían; reentrancia múltiple en botones async, pérdida de selección tras recargar grillas (`CatalogosTab`, `SeguridadAuditoriaTab`), filtros sin conectar (`_cbCampo`, `_cbCampoItem`, `_chkUsarFechas`, `_dtpDesde`/`_dtpHasta`), mutación in-place al cancelar diálogos (`ItemEditorDialog`, `SapConexionDialog`), solapamiento menor en `ChangePasswordDialog`/`ConfiguracionDbDialog` y uso de `Microsoft.VisualBasic.Interaction.InputBox`. | Sonda UNC no bloqueante (`ResolveSafeInitialDirectoryAsync` con `WaitAsync` 1200 ms); bloqueo seguro `_busyDepth` y `RunExportDialogAsync` en hilo secundario; RBAC consistente en todos los formularios, menús contextuales y `NavigationBridge`; diálogo nativo en `ConsultaSapTab`; conservación de selecciones y `AutoScaleMode = AutoScaleMode.Dpi` en los 14 `Form`. |
| **AUD-10** | Media | `DirectPrintService.cs` & `AppTheme.cs` | Segunda pasada de impresión desde `PrintPreviewDialog` reutilizaba cursores de fila sin reiniciar en `BeginPrint`; páginas de totales mostraban cabeceras huérfanas y faltaba verificación de salto de página inferior en `CreateInformePrintDocument`; `LoadAppIcon` y `LoadEmbeddedImage` creaban handles GDI+ repetidos en cada apertura modal. | Reinicio automático de cursores en `doc.BeginPrint` para las 5 factorías `PrintDocument`; supresión de cabeceras de detalle en páginas solo de totales y salto de página inferior en informes; caché singleton/concurrente en `AppTheme.LoadAppIcon()` e imágenes embebidas; limpieza de `Font` personalizados en `Dispose`. |

---

## 3. Verificación Automatizada, Seguridad y Rendimiento (`Antes vs Después`)

### 3.1 Resumen de Ejecución de Pruebas (`07-12-2026`)
- **Compilación `Debug` (`dotnet build -c Debug`):** `0` advertencias, `0` errores.
- **Compilación `Release` (`dotnet build -c Release`):** `0` advertencias, `0` errores (`TreatWarningsAsErrors=true`, `WarningLevel=9999`).
- **Suite xUnit `Release` (`Build-Release.ps1`):** **41 / 41 pruebas aprobadas** (`0` fallos, `0` omitidas, `--blame-hang-timeout 30s`, duración VSTest: `23 s`; corrida detallada previa: `24,72 s`).
- **Suite xUnit `Debug`:** **41 / 41 pruebas aprobadas** (`0` fallos, `0` omitidas, `--blame-hang-timeout 30s`, tiempo total VSTest: `25,59 s`).
  - Unitarias (`DomainAndSecurityTests.cs` [10] + `AuditRegressionDomainTests.cs` [10]): **20/20**
  - Integración (`SqliteAndExportsTests.cs` [6] + `AuditRegressionRepositoryAndImportTests.cs` [4]): **10/10**
  - Funcionales, Concurrencia y Benchmark (`WorkflowAndStressTests.cs` [3] + `AuditRegressionSecurityWorkflowTests.cs` [2]): **5/5**
  - Auditoría UI WinForms STA, DPI, RBAC, Menús Contextuales e Impresión GDI+ (`DesktopUiAuditTests.cs`): **6/6**

### 3.2 Verificaciones Estáticas de Higiene sobre `src/`
- Bloques `catch` vacíos: **0**
- Llamadas bloqueantes en UI (`.Result`, `.GetAwaiter().GetResult()`, `.Wait()`, `Application.DoEvents`): **0**
- Métodos `async void` fuera de eventos: **0**
- Formularios (`Forms/*.cs`) con `AutoScaleMode = AutoScaleMode.Dpi`: **14 / 14**

### 3.3 Comparativa de Rendimiento (`Medición Directa`)

| Métrica Medida | Baseline `v1.2.1` (`22/22`) | Auditado `v1.2.2` (`41/41`) | Variación Observada |
| :--- | :---: | :---: | :--- |
| **Auditoría UI completa (`TodosLosFormulariosYBotones...`)** | `31 s` | `6 s` | **`-80,6 %`** (`PopulateGridFast`, caché GDI+, supresión de dobles consultas y controlador de impresión virtual local en pruebas) |
| **Reinicio `BeginPrint` 5 factorías x2 (`DirectPrintServiceBeginPrint...`)** | `38 s` (con spooler de red predeterminado) | `8 s` | **`-78,9 %`** (evita bloqueo SMB `> 30 s` en automatización) |
| **Benchmark SQLite WAL + 1.500 ítems + 120 pedidos + XLSX/PDF** | `~1 s` (`1 s` VSTest) | `< 1 s` (`810–967 ms`) | Consistente `< 1 s` tras `Private` cache + `synchronous=NORMAL` + índices `NOCASE` |
| **Apertura segura de explorador con UNC offline** | Bloqueo hilo UI (`20–30 s` SMB timeout) | `<= 1.200 ms` (`WaitAsync`) | Elimina congelamientos del hilo WinForms ante carpetas de red inaccesibles |

---

## 4. Archivos Nuevos, Modificados y Eliminados
- **Código de producción actualizado (`42` archivos en `src/`):** `Domain` (3 archivos), `Application` (1 archivo), `Infrastructure` (8 archivos), `Desktop` (30 archivos, incluye optimizaciones en 11 controles, 14 formularios, impresión, tema/gráficos, puente contextual y ciclo de vida en `Program.cs`).
- **Código muerto eliminado:** Clase `DoubleBufferedPanel` (`DoubleBufferedControls.cs`), paquete `Microsoft.Extensions.DependencyInjection` y recurso `cambiaso_emblem.png` embebido en `SolicitudImportaciones.Desktop.csproj`.
- **Pruebas agregadas / ampliadas (`4` archivos en `tests/`):** `AuditRegressionDomainTests.cs`, `AuditRegressionRepositoryAndImportTests.cs`, `AuditRegressionSecurityWorkflowTests.cs` y ampliación de `DesktopUiAuditTests.cs` (+19 ejecuciones xUnit nuevas).
- **Documentación y empaquetado (`v1.2.2`):** `VERSION.txt`, `Directory.Build.props`, `installer/SolicitudImportaciones.iss`, `installer/InfoSoftware.rtf`, banners `installer/assets/*`, `CHANGELOG.md`, `README.md`, `Instalador/README.md` y documentación en `docs/`.

---

## 5. Riesgos Residuales y Supuestos
1. La migración en vivo desde archivos `.mdb`/`.accdb` reales mediante OLE DB depende de la disponibilidad de `Microsoft Access Database Engine` (`ACE.OLEDB.16.0` / `Jet.OLEDB.4.0` 32/64 bits) instalado en la estación que realice la importación puntual.
2. El lanzamiento directo de transacciones SAP GUI (`sapshcut.exe`) y el cifrado DPAPI local requieren sesión de usuario Windows activa y cliente SAP GUI instalado localmente.
3. En equipos sin impresora instalada en Windows, `ShowPreviewDialog` / `PrintWithDialog` captura limpiamente `InvalidPrinterException` informando mediante alerta y bitácora sin provocar cierres inesperados.
