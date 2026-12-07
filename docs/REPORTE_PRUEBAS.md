# Reporte de Pruebas y Auditoría de Calidad — v1.2.2

## 1. Cobertura de Pruebas Automatizadas (xUnit `.NET 11`)

La solución incorpora **41 ejecuciones automatizadas** (`Debug` y `Release`, `0` advertencias, `0` errores) distribuidas en 4 suites dentro de `tests/SolicitudImportaciones.Tests/`:

| Categoría | Archivo(s) de Pruebas | Casos Verificados | Estado |
| :--- | :--- | :--- | :---: |
| **Unit Testing** | `Unit/DomainAndSecurityTests.cs` y `Unit/AuditRegressionDomainTests.cs` | Cálculos multimoneda (`EURO`, `USD`, `DKK`, `LIBRAS`, `CLP`), descuentos negativos y clampeo en cero, correlativos anti-bug VBA y cruce sobre `1.000.000`, swap tasas 2013–2019, limpieza SAP `0:00:00` y fechas Access cero (`1899-12-30` / `30/12/1899`), `SanitizeFileName`/`TryParseDecimalInput`, PBKDF2-SHA256, lockout, RBAC y `portable.flag` | 20/20 |
| **Integration Testing** | `Integration/SqliteAndExportsTests.cs` y `Integration/AuditRegressionRepositoryAndImportTests.cs` | Inicialización SQLite WAL `v4` (`journal_mode=wal`, `quick_check=ok`), `ApplyMdbBatchAsync` sin `CASCADE` destructivo + preservación `pedido_proforma`, asignación FIFO multi-línea y cálculo de pendientes sin duplicación, rechazo descuento negativo / colisiones / duplicación atómica, lectura SAP P020 / ALV / CSV RFC-4180 + `Windows-1252`, SAP PRD `192.168.3.87:3201` + DPAPI, CRUD/Moderación e informes XLSX/PDF | 10/10 |
| **Functional, Concurrency & Benchmark** | `Functional/WorkflowAndStressTests.cs` y `Functional/AuditRegressionSecurityWorkflowTests.cs` | Flujo E2E SAP → Cotización → TE → Anulación → Dashboard; concurrencia 1.500 ítems WAL; benchmark 1.500 ítems + 120 pedidos + XLSX/PDF (`< 1 s`); bloqueo atómico ante intentos fallidos concurrentes y protección de perfiles sistema / último `SeguridadAdmin` | 5/5 |
| **UI, DPI, Print & Context Menus** | `UI/DesktopUiAuditTests.cs` | Instanciación STA de los `14` diálogos/formularios (`AutoScaleMode.Dpi`, layouts heterogéneos sin solapamiento) + `MainForm` + `9` módulos; botones con icono, texto y click; `ContextMenuStrip` completo; puente cruzado; reinicio `BeginPrint` en las `5` factorías GDI+ de `DirectPrintService`; bloqueo ReadOnly + RBAC Visor / Planificador / Bodega | 6/6 |

---

## 2. Verificaciones de Campo Adicionales Ejecutadas sobre Datos Reales

Además de las **41 pruebas automatizadas**, se ejecutaron verificaciones reales con los binarios (`SolicitudImportaciones.exe` x64 Self-Contained) y copia productiva de **`BDPañol.mdb`**:

1. **Auditoría MDB (`--audit-mdb`):** Lectura íntegra de las **14 tablas** (`8.982 ITEM`, `8.130 COSTOS_ITEM`, `51 GRUPOS`, `2.613 GRUPOS_ITEM`, `149 DESTINO_ITEM`, `291 DESTINOS_ITEM`, `31 CONSULTAS_STOCK_ITEM`, `32.143 ITEMS_CONSULTA`, `15 COTIZACIONES`, `165 DETALLE_COTIZACION`, `1.315 PEDIDOS`, `7.938 DETALLE_PEDIDO`, `13 ITEM_RECIBIDOS`, `132 PEDIDO_PROFORMA`), detectando **32 líneas huérfanas** en `DETALLE_PEDIDO`.
2. **Migración completa (`--import-mdb`):** Migración completa hacia SQLite WAL `v4` con `8.982` ítems, `1.315` pedidos, `7.906` líneas válidas y **`9.355` anomalías históricas saneadas** (`JournalMode=wal; QuickCheck=ok`).
3. **Verificación de Modo Portable (`--verify-portable`), Integridad DB (`--probe-db`) e Instalador Inno Setup 7:** Empaquetado limpio en `Instalador/` con verificación de integridad SHA-256 (`docs/AUDITORIA_INTEGRAL.md`).
