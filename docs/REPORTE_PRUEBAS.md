# Reporte de Pruebas y Auditoría de Calidad — v1.1.0

## 1. Cobertura de Pruebas Automatizadas (xUnit `.NET 11`)

La solución incorpora **21 casos de prueba automatizados** distribuidos en 5 disciplinas dentro de `tests/SolicitudImportaciones.Tests/`:

| Categoría | Archivo de Pruebas | Casos Verificados | Estado |
| :--- | :--- | :--- | :---: |
| **Unit Testing** | `Unit/DomainAndSecurityTests.cs` | Cálculos multimoneda (`EURO`, `USD`, `DKK`, `LIBRAS`, `CLP`), costos anexos `A1..A4`, estados de recepción, rechazo de cantidades negativas, correlativos anti-bug VBA, swap tasas 2013-2019, limpieza SAP `0:00:00`, fechas mixtas, PBKDF2-SHA256, bloqueo tras 5 intentos fallidos, RBAC y `portable.flag` | 10/10 |
| **Integration Testing** | `Integration/SqliteAndExportsTests.cs` | Inicialización SQLite WAL v3 (`journal_mode=wal`, `quick_check=ok`), CRUD completo, bloqueo físico con recepciones en bodega, backup online WAL, lectura SAP P020 histórico y ALV, validación SAP PRD `192.168.3.87:3201` + cifrado DPAPI local (`ProtectSecret`/`UnprotectSecret`), CRUD/Moderación/Duplicación PE/TE (`barriagada`) e informes Excel (`.xlsx`) y PDF (`%PDF-`) | 5/5 |
| **Functional Testing** | `Functional/WorkflowAndStressTests.cs` | Flujo extremo a extremo: importación CSV SAP P020 → generación pedido `TE` → asignación N° Pedido SAP → pendientes → anulación → Dashboard → eliminación controlada | 1/1 |
| **Stress & Benchmark** | `Functional/WorkflowAndStressTests.cs` | Carga masiva de 1.500 ítems + 30 consultas concurrentes paralelas sobre SQLite WAL y benchmark integral con 1.500 ítems + 1.500 filas stock + 120 pedidos + Dashboard + joins + exportación combinada XLSX/PDF ejecutado en < 1 s (`quick_check=ok`) | 2/2 |
| **UI, Print & RBAC** | `UI/DesktopUiAuditTests.cs` | Instanciación STA de los 12 diálogos (`SapConexionDialog` incluido) + `MainForm` + navegación por los 9 módulos; verificación por reflexión de `Icon`, `Text`, ancho mínimo sin recorte (`TextRenderer`), `EventClick` y cero solapamientos; puente cruzado (`SendItemsToQuote`, `SendItemsToNewOrder`, `OpenOrderInEditor`, `OpenReceptionForOrder`); renderizado GDI+ `DirectPrintService` (`Pedido` + `InformeConsolidado`) y RBAC para los 4 roles (`Administrador`, `Planificador Compras`, `Bodega / Recepción`, `Consulta / Visor`) | 3/3 |

---

## 2. Verificaciones de Campo Adicionales Ejecutadas sobre Datos Reales

Además de las **21 pruebas automatizadas**, se ejecutaron verificaciones reales con los binarios `v1.1.0` (`SolicitudImportaciones.exe` x64 Self-Contained) y copia productiva de **`BDPañol.mdb`**:

1. **Auditoría MDB (`--audit-mdb`):** Lectura íntegra de las **14 tablas** (`8.982 ITEM`, `8.130 COSTOS_ITEM`, `51 GRUPOS`, `2.613 GRUPOS_ITEM`, `149 DESTINO_ITEM`, `291 DESTINOS_ITEM`, `31 CONSULTAS_STOCK_ITEM`, `32.143 ITEMS_CONSULTA`, `15 COTIZACIONES`, `165 DETALLE_COTIZACION`, `1.315 PEDIDOS`, `7.938 DETALLE_PEDIDO`, `13 ITEM_RECIBIDOS`, `132 PEDIDO_PROFORMA`), detectando **32 líneas huérfanas** en `DETALLE_PEDIDO`.
2. **Migración completa (`--import-mdb`):** Migración completa hacia SQLite WAL v3 con `8.982` ítems, `1.315` pedidos, `7.906` líneas válidas y **`9.355` anomalías históricas saneadas** (`JournalMode=wal; QuickCheck=ok`).
3. **Inspección visual directa de los 9 módulos y diálogos:** Captura (`--capture-screenshots`) y revisión visual de las **11 imágenes PNG** en `docs/screenshots/`, ajustando columnas del panel **Informes y Moderación** y barras de herramientas de **Consulta SAP P020** para eliminar recortes horizontales.
4. **Verificación de Modo Portable (`--verify-portable`) e Instalador Inno Setup 7 (`/VERYSILENT`):** Empaquetado limpio en `Instalador/` con verificación de integridad SHA-256.
