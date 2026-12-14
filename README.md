# Solicitud de Importaciones v1.4.7 — Cambiaso Hnos. S.A.C.

<div align="center">

<img src="installer/assets/app_logo.png" alt="Logo Solicitud de Importaciones" width="112" />

**Sistema Corporativo Prioritario de Solicitudes PE/TE, Moderación e Informes, Cotizaciones, Recepción Bodega y Catálogos**

[![CI](https://img.shields.io/github/actions/workflow/status/barriagada666-collab/SOLICITUD_IMPORTACIONES/ci.yml?branch=main&label=CI&logo=github&style=for-the-badge&labelColor=24292f)](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/actions/workflows/ci.yml) ![Version](https://img.shields.io/badge/Release-v1.4.7-8b5cf6?style=for-the-badge&labelColor=4c1d95&logoColor=white) ![.NET 11](https://img.shields.io/badge/.NET-11.0%20WinForms%20x64-512bd4?style=for-the-badge&labelColor=2d1b69&logoColor=white) ![SQLite WAL v3](https://img.shields.io/badge/Database-SQLite%20WAL%20v3-0d9488?style=for-the-badge&labelColor=115e59&logoColor=white) ![Inno Setup 7](https://img.shields.io/badge/Installer-Inno%20Setup%207%20Zero--Dep-0891b2?style=for-the-badge&labelColor=164e63&logoColor=white) [![Plataformas](https://img.shields.io/badge/Plataformas-Windows-f97316?style=for-the-badge&logoColor=white&labelColor=9a3412)](https://github.com/barriagada666-collab) [![Licencia](https://img.shields.io/badge/Licencia-MIT-ca8a04?style=for-the-badge&logoColor=white&logo=gnu&labelColor=713f12)](https://github.com/barriagada666-collab) ![Tests](https://img.shields.io/badge/Automated%20Tests-60%2F60%20Passed-059669?style=for-the-badge&labelColor=064e3b&logoColor=white)

</div>

---

## Descripción General

**Solicitud de Importaciones v1.4.7** moderniza y reemplaza íntegramente la plataforma legacy basada en Excel VBA (`Generacion de pedidos Repuestos P020.xls`, `Recepcion De Importaciones P020.xls`) y Microsoft Access (`BDPañol.mdb`), consolidando toda la lógica operativa en **.NET 11 (`net11.0-windows` WinForms x64)** con persistencia transaccional **SQLite WAL v3**, **cero dependencias externas en el cliente**, **reportes Excel/PDF/Impresión GDI+ corporativos a 3 decimales** y **menús contextuales de clic derecho completos en todos los formularios**.

> **Versión:** `v1.4.7`. Los paquetes oficiales y sus checksums se publican en [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases). Véanse [CHANGELOG.md](CHANGELOG.md), [AUDITORIA.md](AUDITORIA.md) e [INFORME_FINAL.md](INFORME_FINAL.md).

### Mejoras Clave (`v1.4.7`)

- **Dashboard Ejecutivo Modernizado (8 Tarjetas KPI Corporativas):** Incorpora métricas reales por lógica de negocio: **Solicitudes Este Mes (`PE` / `TE`)**, **Solicitudes Año en Curso (`PE` / `TE`)**, **Histórico Activo (`PE` / `TE`)**, **Monto Activo Acumulado (CLP)**, **Proveedor Principal (Top 3 con Tooltip)**, **Cantidad por Trámite (`Repuesto` / `Inst. Inmediata` / `Urgente`)**, **Análisis de Proformas (`Con archivo` / `Pedidos`)** y **Control Bodega, SAP y Maestro (`Pendientes` / `Sin N° SAP`)**, con tarjetas clicables y accesos rápidos en una sola fila.
- **Reordenamiento Prioritario en Navegación Lateral:** **Análisis Proformas (`Ctrl+4`)** se ubica directamente debajo de **Informes y Moderación (`Ctrl+3`)**, desplazando Cotizaciones (`Ctrl+5`), Recepción Bodega (`Ctrl+6`), Catálogos (`Ctrl+7`), Migración Access (`Ctrl+8`) y Seguridad (`Ctrl+9`), con puente de navegación tipado libre de índices frágiles.
- **Validación:** **60/60** pruebas automatizadas aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores.

### Mejoras Clave (`v1.4.6`)

- **Vista Previa Corporativa Instantánea (`CorporatePrintPreviewDialog`) y Prioridad `Microsoft Print to PDF`:** Elimina el congelamiento causado por impresoras de red predeterminadas en estado de error o fuera de línea; renderiza todas las vistas previas en memoria GDI+ a 200 DPI (< 200 ms) sin tocar el Print Spooler e incluye selector de impresora integrado (`Microsoft Print to PDF` primero, impresión directa a elegida o diálogo completo de Windows `Elegir Impresora...`).
- **Impresión Directa Sin Bloqueos (`DirectPrintService`):** Preconfigura impresora local segura (`Microsoft Print to PDF`) antes de consultar orientación/márgenes y recuerda la impresora seleccionada por el usuario dentro de la sesión.
- **Validación:** **59/59** pruebas automatizadas aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores (`WarningLevel=9999`, `TreatWarningsAsErrors=true`).

### Mejoras Clave (`v1.4.5`)

- **Soporte Real de Descuentos Históricos en Líneas PE/TE y Análisis de Proformas:** `ImportacionCalculator` y `DetallePedidoDialog` admiten líneas legítimas de descuento heredadas de `BDPañol.mdb` (`PE-336`, `PE-601`, `PE-953` con cantidad o costo unitario negativo excluyente) rechazando únicamente valores doble-negativos inválidos.
- **Optimización SQLite WAL v3 (Esquema `v8`) y `ProformasTab`:** Índices dedicados (`idx_det_pedido_proforma_nc`, `idx_pedido_proforma_id_nc`), saneamiento de marcadores legacy `'0'`, cancelación de consultas concurrentes (`CancellationTokenSource`), limpieza en 1 sola consulta (`_suppressFilterEvents`) y verificación asíncrona de rutas UNC sin bloquear la interfaz (< 90 ms en 1.321 proformas).
- **Validación:** **58/58** pruebas automatizadas aprobadas en `Debug` y `Release`; auditoría completa sobre **1.316** pedidos y **1.321** proformas reales con `0` errores y `0` advertencias.

### Mejoras Clave (`v1.4.4`)

- **Administración CRUD Completa de Usuarios (Módulo Seguridad `Ctrl+8`):** Alta, edición completa (incluyendo nombre de usuario, nombre completo, perfil RBAC, reseteo de contraseña con botón **Ver / Generar**, activación, cambio forzado y **Desbloquear** bloqueo temporal) y **Eliminar** protegido contra auto-eliminación o retiro del último Administrador activo, con menú contextual CRUD en todo el módulo.
- **Nuevo Módulo 9 — Análisis e Informe de Proformas (`Ctrl+9`):** Consulta e informe maestro-detalle de proformas vinculadas a solicitudes PE/TE filtrable por planta, estado, rango de fechas, adjunto y búsqueda en vivo, con KPIs a **3 decimales**, salto directo a la solicitud PE/TE, apertura de archivo adjunto, vista previa/impresión GDI+ y exportación oficial **Excel (`.xlsx`)** y **PDF**.
- **Separación Explícita `Prev. Solicitud` vs `Prev. Ficha` (`v1.4.3`) y Previsualización sin Guardar (`v1.4.2`):** Vista previa oficial corporativa de Solicitud PE/TE independiente de la ficha resumen de registros en todos los formularios y menús de clic derecho.
- **Validación:** **57/57** pruebas automatizadas aprobadas en `Debug` y `Release`; compilación estricta con **0 advertencias y 0 errores**.

### Mejoras Clave (`v1.4.0`)

- **CRUD Completo y Reordenamiento en Solicitudes PE/TE:** Edición inline en grilla o mediante modal (`DetallePedidoDialog` con doble clic o clic derecho) para **N°, Cód. SAP, Cód. Proveedor, Destino, Proforma, Denominación, Cantidad, Valor y Moneda**, además de **Subir / Bajar / Duplicar línea** y sincronización automática con el maestro `ITEM`.
- **Precisión de 3 Decimales (`0,000`) en Todo el Sistema:** Cálculos financieros y visualización unificada a **3 decimales** (`#,##0.000` / `$ #,##0.000`) en todos los importes, costos anexos, tasas y **TOTAL EN PESOS (CLP)** en formularios, Excel, PDF e Impresión Directa GDI+.
- **Bloque Oficial `DE / PARA / CC` Editable por Solicitud:** Nuevo diálogo `RemitentesDestinatariosDialog` (botón **DE / PARA / CC** y menú contextual) con valores predeterminados por planta y persistencia por pedido en **SQLite esquema v6**, replicando fielmente la hoja impresa oficial (`ENVIADO`, `DE` con cargos, `PARA` y `CC` separados, `ASUNTO` y `TRÁMITE`, sin bloques heredados de consulta).
- **Validación:** **55/55** pruebas automatizadas aprobadas en `Debug` y `Release`; compilación estricta con **0 advertencias y 0 errores**.

### Mejoras Clave (`v1.3.1`)

- **Limpieza Integral de Proyecto y Eliminación de Consulta SAP:**
  - Se removieron completamente el módulo **Consulta SAP**, diálogo y conector **SAP PRD**, lector Excel/CSV P020 y la dependencia `ExcelDataReader` (sin afectar los códigos de negocio registrados en ítems y órdenes).
  - La navegación principal quedó simplificada y enfocada en **8 módulos productivos (`Ctrl+1` .. `Ctrl+8`)**, con migración automática no destructiva a **esquema interno v5** sobre **SQLite WAL v3** que depura permisos legados conservando intactos los roles personalizados.
- **Informes y Moderación CRUD con Rango Mensual Automático (`Ctrl+3`):**
  - El filtro de fechas de **Informes y Moderación (`PedidosGestionTab`)** arranca **activado por defecto** (y también al pulsar **Limpiar**) desde el **1° día del mes en curso hasta la fecha de hoy**, agilizando la gestión diaria de solicitudes **PE** y **TE**.
  - Columnas de listado ensanchadas (`Planta`, `Líneas`, `Creado Por`, `Fecha`) para evitar recortes en títulos, junto con moderación auditada de estados (`Activo`, `Pendiente`, `Completado`, `Anulado`), duplicación rápida PE/TE, eliminación controlada e informes **Excel (`.xlsx`)**, **PDF** e **Impresión Directa GDI+**.
- **Exportables Excel (`.xlsx`), PDF e Impresión Directa GDI+ Corporativos:**
  - Banda corporativa azul marino oscuro (`#0B253A`) con wordmark **Cambiaso**, ajuste garantizado a **1 página de ancho (`FitToPages(1, 0)`)**, alturas dinámicas para textos largos, soporte de **descuentos negativos**, **tasas FX (`LIBRA/DKK -> USD -> EUR -> CLP`)**, firmas separadas y pie de página paginado.
- **Menús Contextuales (Clic Derecho) de Visualización, Impresión y CRUD en Todo el Sistema:**
  - Clic derecho sobre **cualquier grilla o formulario** abre acciones contextuales RBAC: **Visualizar Ficha / Detalle** (`EntityPreviewDialog`), **Previsualizar Impresión**, **Imprimir Directo** (`PrintDialog`), acciones **CRUD completas** según módulo y copia rápida al portapapeles.
- **Rendimiento, Estabilidad High-DPI y Migración `BDPañol.mdb`:**
  - SQLite WAL v3 (`SqliteCacheMode.Private`, `cache_size = 32 MB`, `temp_store = MEMORY`, índices `COLLATE NOCASE`), sondas UNC asíncronas sin bloqueo UI, `AutoScaleMode.Dpi` en los **13** formularios y validación automatizada **41/41** en `Debug` y `Release` (`0 errores, 0 advertencias`).
- **Empaquetado Dual Zero-Dependencias:** Instalador Windows x64 **Inno Setup 7** (`SolicitudImportaciones_Setup_v1.4.7_x64_SelfContained.exe`, consulta siempre ruta de instalación con valor por defecto `C:\Temp\SolicitudImportaciones\`) + Paquete **Portable ZIP** (`portable.flag`).

---

## Vistas del Sistema (Capturas Reales v1.4.7)

### Inicio de Sesión y Visualizador de Fichas
| Autenticación RBAC | Visualizador Corporativo (`EntityPreviewDialog`) |
| :---: | :---: |
| ![Login](docs/screenshots/login.png) | ![Visualizador](docs/screenshots/entity_preview.png) |

### Tablero Ejecutivo, Solicitudes PE/TE e Informes y Moderación
| Dashboard Ejecutivo (`Ctrl+1`) | Solicitudes Planta PE / TE (`Ctrl+2`) | Informes y Moderación CRUD (`Ctrl+3`) |
| :---: | :---: | :---: |
| ![Dashboard](docs/screenshots/dashboard.png) | ![Pedidos PE/TE](docs/screenshots/pedidos.png) | ![Informes y Moderación](docs/screenshots/gestion_pedidos.png) |

### Análisis de Proformas, Cotizaciones y Recepción en Bodega
| Análisis de Proformas (`Ctrl+4`) | Solicitudes de Cotización (`Ctrl+5`) | Recepción en Bodega (`Ctrl+6`) |
| :---: | :---: | :---: |
| ![Análisis de Proformas](docs/screenshots/proformas.png) | ![Cotizaciones](docs/screenshots/cotizaciones.png) | ![Recepción](docs/screenshots/recepciones.png) |

### Catálogos, Migración Access y Seguridad
| Catálogos y Firmantes (`Ctrl+7`) | Migración `BDPañol.mdb` → SQLite (`Ctrl+8`) | Seguridad RBAC y Auditoría (`Ctrl+9`) |
| :---: | :---: | :---: |
| ![Catálogos](docs/screenshots/catalogos.png) | ![Migración MDB](docs/screenshots/migracion_mdb.png) | ![Seguridad](docs/screenshots/seguridad.png) |

---

## Instalación y Uso Rápido (Usuario Final)

### Opción A — Instalador Corporativo Zero Dependencias (Recomendado)
1. Descargue **`SolicitudImportaciones_Setup_v1.4.7_x64_SelfContained.exe`** desde la sección [Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases) (ver detalles y SHA-256 en [Instalador/README.md](Instalador/README.md)).
2. Ejecute el asistente: preguntará siempre la carpeta de destino (por defecto **`C:\Temp\SolicitudImportaciones\`**) sin requerir permisos de administrador elevados.
3. Al iniciar por primera vez:
   - En una base nueva, un asistente solicita crear la primera cuenta Administrador con usuario y clave elegidos por la organización; no hay credencial predeterminada. En bases existentes, la migración obliga a cambiar la clave de la cuenta heredada `barriagada` al iniciar sesión. Consulte [la revisión de seguridad](docs/AUDITORIA_REVISION.md) y rote cualquier clave previamente distribuida.
   - Para importar la historia productiva desde Microsoft Access, vaya a **Migración Access (`Ctrl+8`)**, seleccione **`BDPañol.mdb`**, pulse **Auditar BD** y luego **Migrar SQLite WAL**.
   - Los registros quedan en `Logs\`; los errores se organizan por fecha y módulo en `Logs\Errors\yyyy-MM-dd\`. Si la carpeta de instalación no admite escritura, la aplicación usa `%LocalAppData%\Cambiaso\SolicitudImportaciones\Logs`.

### Opción B — Paquete Portable (`portable.flag`)
1. Descargue y descomprima **`SolicitudImportaciones_Portable_v1.4.7_win-x64.zip`** en cualquier carpeta o unidad de red/USB con permisos de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. Al detectar **`portable.flag`**, el sistema guardará automáticamente `Config\appsettings.json`, `Data\solicitud_importaciones.db` (SQLite WAL v3) y `Logs\` junto al ejecutable.

---

## Estructura del Repositorio

```text
SOLICITUD_IMPORTACIONES/
├── .github/workflows/           # Pipelines CI (.NET 11) y Release (Inno Setup 7)
├── docs/                        # Auditoría integral, manuales, arquitectura y capturas v1.3.1
├── installer/                   # Script Inno Setup 7, AssetBuilder GDI+ y assets v1.3.1
├── Instalador/                  # Artefactos finales Release, paquete portable y SHA-256
├── legacy/                      # Referencia histórica excluida de los archivos fuente de Release
├── scripts/Build-Release.ps1    # Automatización integral Build + Test + Publish + Inno Setup 7
├── src/
│   ├── SolicitudImportaciones.Domain/
│   ├── SolicitudImportaciones.Application/
│   ├── SolicitudImportaciones.Infrastructure/
│   └── SolicitudImportaciones.Desktop/
└── tests/SolicitudImportaciones.Tests/
```

---

## Compilación y Pruebas para Desarrolladores

```powershell
# Compilar en Debug y Release (0 errores, 0 advertencias)
dotnet restore SolicitudImportaciones.sln
dotnet build SolicitudImportaciones.sln -c Debug --no-restore
dotnet build SolicitudImportaciones.sln -c Release --no-restore

# Ejecutar las 49 pruebas (Unit, Integration, Functional, Stress/Benchmark, UI + RBAC)
dotnet test SolicitudImportaciones.sln -c Release --no-build --blame-hang-timeout 30s

# Generar instalador Inno Setup 7 + paquete portable + checksums SHA-256
.\scripts\Build-Release.ps1
```

---

## Documentación Técnica Detallada

- [Auditoría Integral de Ingeniería, Seguridad y Calidad (`v1.3.1`)](docs/AUDITORIA_INTEGRAL.md)
- [Auditoría de BDPañol.mdb y Macros Legacy VBA](docs/AUDITORIA_BD_Y_LEGACY.md)
- [Arquitectura Limpia, Esquema SQLite WAL v3 y Seguridad RBAC](docs/ARQUITECTURA.md)
- [Manual Funcional de Usuario](docs/MANUAL_FUNCIONAL.md)
- [Guía de Compilación, Pruebas y Despliegue](docs/COMPILACION_Y_DESPLIEGUE.md)
- [Reporte de Pruebas Automatizadas y Verificaciones](docs/REPORTE_PRUEBAS.md)
- [Registro de Cambios (`CHANGELOG.md`)](CHANGELOG.md)
- [Licencia (`LICENSE`)](LICENSE)

---

## Créditos

Desarrollado para **Cambiaso Hnos. S.A.C.** — Departamento de Mantención e Importaciones (`.NET 11` + `SQLite WAL v3` + `Inno Setup 7`).
