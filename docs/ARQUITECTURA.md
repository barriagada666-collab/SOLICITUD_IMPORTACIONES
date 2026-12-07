# Arquitectura de Software y Diseño Técnico

## 1. Visión General (Clean Architecture / Capas)

La solución **Solicitud de Importaciones** (`SolicitudImportaciones.sln`) adopta una arquitectura limpia en **.NET 11 (`net11.0` / `net11.0-windows`)**:

```mermaid
flowchart TB
    UI["SolicitudImportaciones.Desktop<br/>WinForms PerMonitorV2 · 9 Módulos · ContextMenu CRUD · DirectPrint"]
    APP["SolicitudImportaciones.Application<br/>Casos de Uso · RBAC · PBKDF2-SHA256 · Contratos"]
    INF["SolicitudImportaciones.Infrastructure<br/>SQLite WAL v4 · OLE DB 32-bit · SAP DPAPI · ExcelDataReader · ClosedXML · iTextSharp"]
    DOM["SolicitudImportaciones.Domain<br/>Entidades · Enums · Reglas Financieras · Normalización Legacy"]

    UI --> APP
    UI --> INF
    INF --> APP
    APP --> DOM
    INF --> DOM
```

### Proyectos de la Solución

| Proyecto | TargetFramework | Responsabilidad Principal |
| :--- | :--- | :--- |
| `SolicitudImportaciones.Domain` | `net11.0` | Entidades (`RepuestoItem`, `PedidoImportacion`, `SapConnectionSettings`, `Cotizacion`, `Usuario`, `PerfilRol`), `ImportacionCalculator`, `DomainNormalizer`. Cero dependencias externas. |
| `SolicitudImportaciones.Application` | `net11.0` | `ImportacionesAppService`, `AuthSessionService`, `PasswordSecurity`, `DefaultRoleProfiles`, `SettingsDiagnosticsService`, interfaces (`ISapConnectorService`, repositorios y exportadores). |
| `SolicitudImportaciones.Infrastructure` | `net11.0` | `SqliteImportacionesRepository` (WAL v4 optimizado), `MdbMigrationService`, `SapStockExcelReader` (Excel/CSV RFC-4180), `SapGuiConnectorService` (TCP/SAP GUI/DPAPI), `ClosedXmlExportService`, `PdfExportService`, `AppSettingsStore`, `AppLogger`. |
| `SolicitudImportaciones.Desktop` | `net11.0-windows` | Shell MDI moderno (`MainForm`), `INavigationBridge`, `ContextMenuHelper` (clic derecho global), `IconFactory`, `DirectPrintService`, 9 `TabControlBase` y 13 diálogos modales especializados (incl. `EntityPreviewDialog`). |
| `SolicitudImportaciones.Tests` | `net11.0-windows` | Pruebas Unitarias, Integración, Funcionales, Estrés/Benchmark WAL, Auditoría UI (WinForms STA + Menús Contextuales + GDI+ Print) y RBAC. |

---

## 2. Esquema SQLite WAL v4 y Optimización

- **Configuración WAL aplicada en cada conexión (`SqliteCacheMode.Private`):**
  ```sql
  PRAGMA journal_mode = WAL;
  PRAGMA synchronous = NORMAL;
  PRAGMA foreign_keys = ON;
  PRAGMA busy_timeout = 8000;
  PRAGMA cache_size = -32000;
  PRAGMA temp_store = MEMORY;
  ```
- **Migración no destructiva v4:** PK compuesta `(id_cotizacion, posicion)` en `detalle_cotizacion` + índice en `id_item`, índice `COLLATE NOCASE` para `item`, `detalle_pedido`, `pedidos`, `item_recibidos`, `grupos_item` y `pedido_proforma`, e inserciones `ON CONFLICT DO UPDATE` sin cascadas destructivas.
- **Respaldo en línea sin cierre:** `SqliteConnection.BackupDatabase(...)` disponible en el diálogo **Configuración de Base de Datos**.
- **Detección automática de entorno (`AppSettingsStore`):**
  - Si existe `portable.flag` junto a `SolicitudImportaciones.exe`, almacena configuración (`Config\appsettings.json`), base (`Data\solicitud_importaciones.db`) y bitácoras (`Logs\`) de forma autónoma junto al ejecutable.
  - En instalación estándar (Inno Setup 7), almacena datos locales en `%LocalAppData%\Cambiaso\SolicitudImportaciones\` permitiendo además apuntar hacia rutas compartidas UNC si la operación lo requiere.

---

## 3. Seguridad RBAC y Credenciales SAP PRD

- **Almacenamiento de credenciales de aplicación:** PBKDF2-HMAC-SHA256 con sal aleatoria criptográfica de 128 bits y `100.000` iteraciones (`CryptographicOperations.FixedTimeEquals`). Administrador preconfigurado: `barriagada` / `Cambias0`.
- **Bloqueo ante fuerza bruta:** Tras `5` intentos fallidos consecutivos, la cuenta se bloquea automáticamente durante `30` segundos registrando cada evento en `audit_log`.
- **Protección DPAPI para SAP PRD (`192.168.3.87:3201` / `PRD`):** `SapGuiConnectorService` cifra localmente las claves SAP mediante `CryptProtectData` (`crypt32.dll`, alcance usuario Windows actual) dentro de `appsettings.json` sin exponer secretos en código ni en GitHub.
- **Matriz de 4 Perfiles Preconfigurados y 13 Permisos (`PermisoSistema`):**
  1. **Administrador:** Acceso total a los 9 módulos, moderación CRUD, SAP PRD, migración Access, respaldos y administración RBAC.
  2. **Planificador Compras:** Gestión de Solicitudes PE/TE, Informes y Moderación, SAP P020, catálogo de repuestos y cotizaciones.
  3. **Bodega / Recepción:** Consulta de stock y órdenes + asignación de N° Pedido SAP + registro de ingresos parciales/totales en bodega.
  4. **Consulta / Visor:** Acceso de solo lectura al Dashboard, órdenes PE/TE, informes, consulta de stock SAP y cotizaciones con bloqueo de escritura.

---

## 4. Pipeline Zero-Dependencias (Importación y Exportación)

- **Lectura SAP P020 (`SapStockExcelReader`):** Utiliza `ExcelDataReader 3.8.0` con soporte `.xls` binario BIFF8, `.xlsx` OpenXML y `.csv`, identificando cabeceras tanto del formato histórico P020 (`Sel / Código / Material / Stk.Min / Stk.Máx / Stk.Libre`) como tablas SAP ALV (`Material / Texto breve / Libre util.`).
- **Exportación Excel (`.xlsx`):** Generada directamente mediante `ClosedXML 0.105.0` reproduciendo fielmente las plantillas corporativas **Planta PE**, **Planta TE**, **Cotización**, **Stock Pendiente**, **Recepción Bodega** y **Auditoría**.
- **Exportación PDF:** Generada directamente mediante `iTextSharp.LGPLv2.Core 3.8.8` con identidad **Cambiaso Hnos. S.A.C.** sin impresoras PDF ni automatización COM de Excel.
