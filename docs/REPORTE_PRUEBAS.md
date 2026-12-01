# Reporte de Pruebas y Auditoría de Calidad — v1.0.0

## 1. Cobertura de Pruebas Automatizadas (xUnit `.NET 11`)

La solución incorpora **18 casos de prueba automatizados** distribuidos en 5 disciplinas dentro de `tests/SolicitudImportaciones.Tests/`:

| Categoría | Archivo de Pruebas | Casos Verificados | Estado |
| :--- | :--- | :--- | :---: |
| **Unit Testing** | `Unit/DomainAndSecurityTests.cs` | Cálculos multimoneda (`EURO`, `USD`, `DKK`, `LIBRAS`, `CLP`), costos anexos `A1..A4`, estados de recepción, rechazo de cantidades negativas, correlativos anti-bug VBA, swap tasas 2013-2019, limpieza SAP `0:00:00`, fechas mixtas, PBKDF2-SHA256, bloqueo tras 5 intentos fallidos, RBAC y `portable.flag` | 10/10 |
| **Integration Testing** | `Integration/SqliteAndExportsTests.cs` | Inicialización SQLite WAL v3 (`journal_mode=wal`, `quick_check=ok`), CRUD completo, bloqueo físico de eliminación con recepciones en bodega, backup online WAL, lectura SAP P020 histórico y ALV, generación y validación estructural Excel (`.xlsx`) y PDF (`%PDF-`) | 3/3 |
| **Functional Testing** | `Functional/WorkflowAndStressTests.cs` | Flujo extremo a extremo: importación CSV SAP P020 → generación pedido `TE` → asignación N° Pedido SAP → pendientes → anulación → Dashboard → eliminación controlada | 1/1 |
| **Stress Testing** | `Functional/WorkflowAndStressTests.cs` | Carga masiva de 1.500 ítems + 30 consultas concurrentes paralelas sobre SQLite WAL verificando cero bloqueos (`database is locked`) e integridad `quick_check=ok` | 1/1 |
| **UI & RBAC Testing** | `UI/DesktopUiAuditTests.cs` | Instanciación STA de los 11 diálogos + `MainForm` + navegación por los 8 módulos; verificación por reflexión de `Icon`, `Text`, ancho mínimo sin recorte en una línea (`TextRenderer`), `EventClick` adjunto y cero solapamientos en todos los botones; puente de navegación cruzada y restricción RBAC para los 4 roles (`Administrador`, `Planificador Compras`, `Bodega / Recepción`, `Consulta / Visor`) | 3/3 |

---

## 2. Verificaciones de Campo Adicionales Ejecutadas sobre Datos Reales

Además de los 18 unit/integration/UI tests reproducibles en cualquier entorno, se ejecutaron pruebas reales con el binario publicado **`SolicitudImportaciones.exe` (x64 Self-Contained)** contra la copia de auditoría de **`BDPañol.mdb`**:

1. **Auditoría MDB (`--audit-mdb`):** Motor `SysWOW64-OLEDB-32bit`, lectura íntegra de las **14 tablas** (`8.982 ITEM`, `8.130 COSTOS_ITEM`, `51 GRUPOS`, `2.613 GRUPOS_ITEM`, `149 DESTINO_ITEM`, `291 DESTINOS_ITEM`, `31 CONSULTAS_STOCK_ITEM`, `32.143 ITEMS_CONSULTA`, `15 COTIZACIONES`, `165 DETALLE_COTIZACION`, `1.315 PEDIDOS`, `7.938 DETALLE_PEDIDO`, `13 ITEM_RECIBIDOS`, `132 PEDIDO_PROFORMA`), detectando **32 líneas huérfanas** en `DETALLE_PEDIDO`.
2. **Migración completa (`--import-mdb`):** Migración completa hacia SQLite WAL v3 con `8.982` ítems, `1.315` pedidos, `7.906` líneas válidas de pedido y **`9.355` anomalías históricas saneadas**, verificando posteriormente **`JournalMode=wal; QuickCheck=ok`** (`--probe-db`).
3. **Inspección visual directa de los 8 módulos:** Captura (`--capture-screenshots`) y revisión de las 9 imágenes en `docs/screenshots/`, corrigiendo ancho de botones en una línea, contraste de encabezados de grilla y márgenes responsivos.
4. **Verificación de Modo Portable (`--verify-portable`):** Extracción limpia de `SolicitudImportaciones_Portable_v1.0.0_win-x64.zip` verificando detección automática de `portable.flag` y base autónoma bajo `Data\solicitud_importaciones.db`.
5. **Verificación de Instalación / Desinstalación Silenciosa (Inno Setup 7):** Probada con `SolicitudImportaciones_Setup_v1.0.0_x64_SelfContained.exe`.
