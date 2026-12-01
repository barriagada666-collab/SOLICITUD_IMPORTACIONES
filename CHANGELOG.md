# Registro de Cambios (Changelog)

Todas las modificaciones relevantes de **Solicitud de Importaciones** se documentan en este archivo siguiendo [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y [Versionado Semántico](https://semver.org/lang/es/).

## [1.2.0] - 01-12-2026

### Agregado
- **Menús Contextuales Completos (Clic Derecho) en Todos los Formularios y Grillas (`ContextMenuHelper`):**
  - Integración unificada en las **14 grillas de módulos y catálogos/diálogos** más **todos los formularios y paneles sin grilla** (`DashboardTab`, `PedidosTab`, `PedidosGestionTab`, `ConsultaSapTab`, `CotizacionesTab`, `RecepcionesTab`, `CatalogosTab`, `MigracionMdbTab`, `SeguridadAuditoriaTab`, `LoginDialog`, `SapConexionDialog`, `ConfiguracionDbDialog`, `ChangePasswordDialog`, `AboutDialog`, `ItemEditorDialog`, `ItemPickerDialog`, `ItemCostosDialog`, `ItemDestinosDialog`, `ItemPendientesDialog`, `RecepcionIngresoDialog`).
  - Selección automática de fila bajo el puntero al hacer clic derecho y habilitación dinámica según permisos RBAC y selección activa.
  - Opciones consistentes en todo el sistema: **Visualizar Ficha / Detalle...**, **Previsualizar Impresión...**, **Imprimir Directo...**, acciones **CRUD completas** específicas de cada entidad, **Copiar Valor / Fila** y **Actualizar**.
- **Visualizador Corporativo de Fichas (`EntityPreviewDialog`):**
  - Modal corporativo de solo lectura para inspeccionar todos los atributos de cualquier fila o formulario con **Previsualizar Impresión**, **Imprimir Directo** y **Copiar Resumen** en un clic.
- **Motor Universal de Vista Previa e Impresión Directa (`DirectPrintService` Extendido):**
  - Soporte nativo GDI+ extendido para **Cotizaciones (`CreateCotizacionPrintDocument`)**, cualquier **Grilla (`CreateGridPrintDocument`)** con paginación automática y ajuste proporcional de columnas, **Fichas de Formulario (`CreateFichaPrintDocument`)** y envío a impresora mediante `PrintDialog` (`PrintWithDialog`) con botón **Imprimir** agregado también en Cotizaciones.
- **Auditoría UI Ampliada (`DesktopUiAuditTests`):** Verifica automáticamente presencia de menú contextual (`Visualizar`, `Previsualizar`, `Imprimir`, iconos) en cada grilla y formulario más renderizado GDI+ multi-formato.

## [1.1.0] - 01-12-2026

### Agregado
- **Prioridad Operativa PE / TE y Nuevo Panel `Informes y Moderación` (`Ctrl+3`):**
  - Reordenación del flujo de trabajo en `MainForm` ubicando **Solicitudes PE / TE** (`Ctrl+2`) y **Informes y Moderación** (`Ctrl+3`) inmediatamente después del **Dashboard Ejecutivo** (`Ctrl+1`).
  - Nuevo módulo `PedidosGestionTab` con filtros multicriterio (`Planta`, `Estado`, `Trámite`, `Rango de Fechas`, búsqueda en vivo sobre N° Pedido, Proveedor o SAP PO), indicadores en línea, moderación auditada de estados (`Activo`, `Pendiente`, `Completado`, `Anulado` con registro `MODERAR_ESTADO`), edición directa (`OpenOrderInEditor`), duplicación hacia `PE` o `TE` (`DuplicatePedidoAsync`), eliminación controlada e informes consolidados nativos en **Excel (`.xlsx`)** y **PDF**.
- **Conector SAP PRD (`192.168.3.87:3201` / `ZMM_PAP`) con DPAPI Local (`SapGuiConnectorService` + `SapConexionDialog`):**
  - Preconfiguración no secreta para `Produccion_PE` (`192.168.3.87`, Instancia `01`, ID `PRD`, Mandante `300`, Usuario `barriagada`).
  - Diagnóstico de conectividad TCP (`TestConnectionAsync`), detección/lanzamiento de `sapshcut.exe` y cifrado local por usuario Windows mediante **Windows DPAPI (`crypt32.dll`)** sin almacenar credenciales en texto plano ni en el repositorio.
- **Impresión Directa Nativa GDI+ (`DirectPrintService`):**
  - Vista previa e impresión directa con identidad corporativa para solicitudes individuales **PE / TE** y para **Informes Consolidados** directamente desde WinForms (`PrintDocument` + `PrintPreviewDialog`).

### Mejorado / Optimizado
- **Rendimiento SQLite WAL v3:** Cache ampliada (`PRAGMA cache_size = -32000`, `temp_store = MEMORY`), índices `COLLATE NOCASE` y compuestos (`idx_pedidos_estado_planta_fecha`, `idx_pedidos_fecha_id`, `idx_det_pedido_pos`, `idx_rec_pedido_item`, `idx_gi_item_grupo`), eliminación de `UPPER(...)` que invalidaba índices en joins SAP y consulta acotada `LIMIT 12` en Dashboard Ejecutivo.
- **Rendimiento de Grillas, Exportación y Formularios WinForms:** Carga por lotes `AppTheme.PopulateGridFast` (`Rows.AddRange`), búsqueda en vivo con debounce (`220 ms`) en Gestión PE/TE, Consulta SAP P020, Catálogos y Selector de Ítems, carga diferida por sub-pestaña en Catálogos, caché en memoria de wordmark y fuentes PDF, y ajuste acotado de columnas ClosedXML.
- **Pruebas Automatizadas Ampliadas (`21/21`):** Nuevas pruebas de integración SAP DPAPI, CRUD/Moderación PE/TE, impresión directa GDI+ y benchmark de rendimiento con 1.500 ítems + 120 pedidos + exportación Excel/PDF (< 1 s).

## [1.0.0] - 01-12-2026

### Agregado
- **Migración integral de plataforma a .NET 11 (`net11.0-windows` x64 Self-Contained):** reemplazo completo de libro Excel VBA `Generacion de pedidos Repuestos P020.xls` y librerías dependientes de Microsoft Office/Access.
- **Motor SQLite WAL v3 (`Microsoft.Data.Sqlite 11.0.0`):** persistencia local/red con `PRAGMA journal_mode=WAL`, respaldo en línea y esquema unificado de 17 tablas + migración de las 14 tablas originales de `BDPañol.mdb`.
- **Módulo de Auditoría y Migración Access (`MdbMigrationService`):** auditoría no destructiva de `BDPañol.mdb` con respaldo automático OLE DB 32 bits (`SysWOW64`), saneamiento de `DETALLE_PEDIDO` huérfanos, corrección de `COSTOS_ITEM` `"cod sap"`, reparación histórica de tasas CLP 2013-2019 (`Total_pesos=1`), limpieza de `"0:00:00"` en N° Pedido SAP y cálculo seguro de correlativos evitando outliers.
- **Lector zero-dependencias SAP P020 (`SapStockExcelReader`):** soporta planillas `.xls` (BIFF8), `.xlsx` y `.csv` manteniendo compatibilidad tanto con formatos históricos `P020.xls` como exportaciones ALV modernas.
- **Exportadores nativos Excel (`.xlsx`) y PDF (`.pdf`):** plantillas corporativas **Cambiaso Hnos. S.A.C.** para Planta PE, Planta TE, Solicitudes de Cotización, Stock Pendiente, Recepción en Bodega y Bitácora de Auditoría sin Excel ni impresoras PDF instaladas.
- **Seguridad RBAC y Auditoría Inmutable:** hashing PBKDF2-HMAC-SHA256 (100.000 iteraciones), bloqueo temporal tras 5 intentos fallidos, 4 perfiles preconfigurados con 13 permisos granulares y bitácora consultable/exportable.
- **Empaquetado Dual:** Instalador Windows x64 zero-dependencias (**Inno Setup 7**) + Paquete Portable (`portable.flag`) con suma de verificación SHA-256.
- **Suite de Pruebas Automatizadas (18 pruebas):** Unitarias, Integración SQLite/SAP/Excel/PDF, Funcionales End-to-End, Estrés de concurrencia WAL y Auditoría UI WinForms + RBAC.
