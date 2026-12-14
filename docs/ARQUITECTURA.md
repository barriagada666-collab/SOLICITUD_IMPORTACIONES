# Arquitectura de Software y Diseño Técnico — v1.4.5

## 1. Visión General (Clean Architecture / Capas)

La solución **Solicitud de Importaciones** (`SolicitudImportaciones.sln`) adopta una arquitectura limpia en **.NET 11 (`net11.0` / `net11.0-windows`)**:

```mermaid
flowchart TB
    UI["SolicitudImportaciones.Desktop<br/>WinForms PerMonitorV2 · 9 Módulos · ContextMenu CRUD · DirectPrint"]
    APP["SolicitudImportaciones.Application<br/>Casos de Uso · RBAC · PBKDF2-SHA256 · Contratos"]
    INF["SolicitudImportaciones.Infrastructure<br/>SQLite WAL v3 · OLE DB 32-bit · ClosedXML · iTextSharp"]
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
| `SolicitudImportaciones.Domain` | `net11.0` | Entidades (`RepuestoItem`, `PedidoImportacion`, `ItemTransferenciaPedido`, `Cotizacion`, `Usuario`, `PerfilRol`), `ImportacionCalculator`, `DomainNormalizer`. Cero dependencias externas. |
| `SolicitudImportaciones.Application` | `net11.0` | `ImportacionesAppService`, `AuthSessionService`, `PasswordSecurity`, `DefaultRoleProfiles`, `SettingsDiagnosticsService`, interfaces de repositorio, migración y exportación. |
| `SolicitudImportaciones.Infrastructure` | `net11.0` | `SqliteImportacionesRepository` (`SQLite WAL v3`, esquema interno `v8`), `MdbMigrationService`, `ClosedXmlExportService`, `PdfExportService`, `AppSettingsStore`, `AppLogger`. |
| `SolicitudImportaciones.Desktop` | `net11.0-windows` | Shell MDI moderno (`MainForm`), `INavigationBridge`, `ContextMenuHelper` (clic derecho global), `IconFactory`, `DirectPrintService`, **9** `TabControlBase` y **15** formularios/diálogos (`AutoScaleMode.Dpi`). |
| `SolicitudImportaciones.Tests` | `net11.0-windows` | Pruebas Unitarias, Integración, Funcionales, Estrés/Benchmark WAL, Auditoría UI (WinForms STA + Menús Contextuales + GDI+ Print) y RBAC. |

---

## 2. Esquema SQLite WAL v3 (Migraciones `v1`–`v8`) y Optimización

- **Configuración WAL aplicada en cada conexión (`SqliteCacheMode.Private`):**
  ```sql
  PRAGMA journal_mode = WAL;
  PRAGMA synchronous = NORMAL;
  PRAGMA foreign_keys = ON;
  PRAGMA busy_timeout = 8000;
  PRAGMA cache_size = -32000;
  PRAGMA temp_store = MEMORY;
  ```
- **Evolución no destructiva del esquema (`schema_migrations`):**
  - **v4:** PK compuesta `(id_cotizacion, posicion)` en `detalle_cotizacion` + índice por `id_item`, índices `COLLATE NOCASE` para `pedidos`, `detalle_pedido`, `item`, `item_recibidos`, `grupos_item` y `pedido_proforma`, e inserciones `ON CONFLICT DO UPDATE` sin cascadas destructivas.
  - **v5 (`v1.3.0`):** Depuración automática de `role_profiles.permisos_json` retirando el permiso obsoleto `4` (`ImportarConsultaSap`) preservando roles personalizados y actualizando las descripciones base heredadas sin texto SAP.
- **Respaldo en línea sin cierre:** `SqliteConnection.BackupDatabase(...)` disponible en el diálogo **Configuración de Base de Datos**.
- **Detección automática de entorno (`AppSettingsStore`):**
  - Si existe `portable.flag` junto a `SolicitudImportaciones.exe`, almacena configuración (`Config\appsettings.json`), base (`Data\solicitud_importaciones.db`) y bitácoras (`Logs\`) de forma autónoma junto al ejecutable.
  - En instalación estándar (`C:\Temp\SolicitudImportaciones\` por defecto o carpeta elegida en Inno Setup 7), almacena configuración y datos operativos locales en `%LocalAppData%\Cambiaso\SolicitudImportaciones\` permitiendo apuntar hacia rutas compartidas UNC si la operación lo requiere.

---

## 3. Seguridad RBAC y Protección de Acceso

- **Almacenamiento de credenciales de aplicación:** PBKDF2-HMAC-SHA256 con sal aleatoria criptográfica de 128 bits y `100.000` iteraciones (`CryptographicOperations.FixedTimeEquals`). Las bases nuevas no siembran usuarios ni contraseñas; el primer administrador se crea mediante asistente y una transacción serializable de uso único. La migración de esquema v7 fuerza el cambio de contraseña de la cuenta heredada `barriagada` en instalaciones existentes (véase [AUDITORIA_REVISION.md](AUDITORIA_REVISION.md)).
- **Bloqueo ante fuerza bruta:** Tras `5` intentos fallidos consecutivos registrados atómicamente en SQLite, la cuenta se bloquea durante `30` segundos dejando trazabilidad en `audit_log`.
- **Matriz de 4 Perfiles Preconfigurados y 12 Permisos (`PermisoSistema`):**
  1. **Administrador:** Acceso total a los **9** módulos, moderación CRUD, análisis de proformas, migración Access, respaldos y administración completa de usuarios y roles RBAC.
  2. **Planificador Compras:** Gestión de Solicitudes PE/TE, Informes y Moderación, catálogo de repuestos y cotizaciones.
  3. **Bodega / Recepción:** Consulta de información y órdenes + asignación de N° Pedido SAP + registro de ingresos parciales/totales en bodega.
  4. **Consulta / Visor:** Acceso de solo lectura al Dashboard, órdenes PE/TE, informes, cotizaciones y bodega con bloqueo de escritura.

---

## 4. Pipeline Zero-Dependencias (Exportación e Impresión)

- **Exportación Excel (`.xlsx`):** Generada directamente mediante `ClosedXML 0.105.1` reproduciendo las plantillas corporativas **Planta PE**, **Planta TE**, **Cotización**, **Informe Consolidado**, **Recepción Bodega** y **Auditoría**.
- **Exportación PDF:** Generada directamente mediante `iTextSharp.LGPLv2.Core 3.8.8` con identidad **Cambiaso Hnos. S.A.C.** sin impresoras PDF ni automatización COM de Excel.
- **Impresión Directa GDI+ (`DirectPrintService`):** Vista previa e impresión directa con encabezados repetidos, cálculo de alturas por envoltura de texto y reinicio de cursores en `BeginPrint`.
