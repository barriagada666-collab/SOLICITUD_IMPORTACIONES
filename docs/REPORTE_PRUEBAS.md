# Reporte de Pruebas y Auditoría de Calidad — v1.3.1

> Este documento describe la baseline publicada `v1.3.1` (41 pruebas). La rama de auditoría actual ejecuta **43 pruebas** (se añadieron cobertura de alta inicial segura y de sincronización de catálogo con permiso), todas aprobadas en Debug y Release; esas cifras nuevas no forman parte de los artefactos publicados.

## 1. Cobertura de Pruebas Automatizadas (xUnit `.NET 11`)

La solución ejecuta **41 pruebas automatizadas** (`Debug` y `Release`, `0` advertencias, `0` errores) distribuidas en 4 suites dentro de `tests/SolicitudImportaciones.Tests/`:

| Categoría | Archivo(s) de Pruebas | Casos Verificados | Estado |
| :--- | :--- | :--- | :---: |
| **Unit Testing** | `Unit/DomainAndSecurityTests.cs` (10) y `Unit/AuditRegressionDomainTests.cs` (4 Fact + 1 Theory/6 casos) | Cálculos multimoneda (`EURO`, `USD`, `DKK`, `LIBRAS`, `CLP`), descuentos negativos y clampeo en cero, correlativos anti-bug VBA y cruce sobre `1.000.000`, swap tasas 2013–2019, limpieza de horas cero Access (`1899-12-30` / `30/12/1899`), `SanitizeFileName`/`TryParseDecimalInput`, PBKDF2-SHA256, lockout, RBAC (`ConsultarInformacion`) y `portable.flag` | 20/20 |
| **Integration Testing** | `Integration/SqliteAndExportsTests.cs` (5) y `Integration/AuditRegressionRepositoryAndImportTests.cs` (4) | Inicialización SQLite WAL `v3` (`journal_mode=wal`, `quick_check=ok`), migración automática esquema **v5** (retiro de permiso obsoleto `4` preservando roles personalizados), `ApplyMdbBatchAsync` sin `CASCADE` destructivo + preservación `pedido_proforma`, asignación FIFO multi-línea, rechazo descuento negativo / colisiones, filtro mensual `1° día del mes .. hoy` en `GetPedidosFiltradosAsync`, CRUD/Moderación e informes XLSX/PDF sin recortes | 9/9 |
| **Functional, Concurrency & Benchmark** | `Functional/WorkflowAndStressTests.cs` (3) y `Functional/AuditRegressionSecurityWorkflowTests.cs` (2) | Flujo E2E Cotización → Pedido TE → Anulación → Eliminación → Dashboard; concurrencia 1.500 ítems WAL; benchmark 1.500 ítems + 120 pedidos + filtro mensual + XLSX/PDF; bloqueo atómico ante intentos fallidos concurrentes y protección de perfiles sistema / último `SeguridadAdmin` | 5/5 |
| **UI, DPI, Print & Context Menus** | `UI/DesktopUiAuditTests.cs` (7) | Instanciación STA de los **13** formularios/diálogos (`AutoScaleMode.Dpi`, layouts sin solapamiento) + `MainForm` + **8** módulos; botones con icono, texto y click; `ContextMenuStrip` completo; puente cruzado (`ItemTransferenciaPedido`); reinicio `BeginPrint` en las `5` factorías GDI+ de `DirectPrintService`; bloqueo ReadOnly + RBAC Visor / Planificador / Bodega; verificación de filtro mensual por defecto (`1° del mes .. hoy`) y botón **Limpiar** en `Informes y Moderación` | 7/7 |

---

## 2. Verificaciones en Vivo del Binario `v1.3.1` (`SolicitudImportaciones.exe` win-x64)

1. **`--verify-portable` (Modo Instalado y Portable):** Confirmado `PortableMode=False` en `publish\win-x64` (`%LocalAppData%\Cambiaso\SolicitudImportaciones` para datos) y `PortableMode=True` en `publish\portable_stage` con `portable.flag` (`Config\`, `Data\`, `Logs\` locales).
2. **`--probe-db` (SQLite WAL v3):** Verificada creación de esquema, respuesta `Ruta SQLite verificada. JournalMode=wal; QuickCheck=ok`.
3. **`--capture-screenshots` (Renderizado UI en Vivo):** Capturadas 10 vistas actualizadas en [docs/screenshots](screenshots/) (`login`, `entity_preview`, `dashboard`, `pedidos`, `gestion_pedidos`, `cotizaciones`, `recepciones`, `catalogos`, `migracion_mdb`, `seguridad`), validando eliminación total de Consulta SAP y filtro de fechas `1° día del mes .. hoy` activo en `Informes y Moderación`.
4. **Línea Base Histórica `BDPañol.mdb` (`--audit-mdb` / `--import-mdb`):** Referencia de auditoría sobre las 14 tablas originales (`8.982 ITEM`, `1.315 PEDIDOS`, `7.938 DETALLE_PEDIDO` con `32` líneas huérfanas y `9.355` anomalías históricas saneadas) documentada en [Auditoría de BD y Legacy](AUDITORIA_BD_Y_LEGACY.md).
