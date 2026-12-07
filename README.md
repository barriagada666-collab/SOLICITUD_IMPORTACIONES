# Solicitud de Importaciones v1.2.2 — Cambiaso Hnos. S.A.C.

<div align="center">

<img src="installer/assets/app_logo.png" alt="Logo Solicitud de Importaciones" width="112" />

**Sistema Corporativo Prioritario de Solicitudes PE/TE, Moderación e Informes, SAP PRD / P020, Cotizaciones y Recepción Bodega**

![.NET 11](https://img.shields.io/badge/.NET-11.0%20WinForms%20x64-0B3C5D?style=for-the-badge)
![SQLite WAL v4](https://img.shields.io/badge/Database-SQLite%20WAL%20v4-0891B2?style=for-the-badge)
![Inno Setup 7](https://img.shields.io/badge/Installer-Inno%20Setup%207%20Zero--Dep-059669?style=for-the-badge)
![Tests](https://img.shields.io/badge/Automated%20Tests-41%2F41%20Passed-059669?style=for-the-badge)
![Version](https://img.shields.io/badge/Release-v1.2.2-C9A46E?style=for-the-badge)

</div>

---

## Descripción General

**Solicitud de Importaciones v1.2.2** moderniza y reemplaza íntegramente la plataforma legacy basada en Excel VBA (`Generacion de pedidos Repuestos P020.xls`, `Recepcion De Importaciones P020.xls`) y Microsoft Access (`BDPañol.mdb`), migrando toda la lógica de negocio a **.NET 11 (`net11.0-windows` WinForms x64)** con persistencia transaccional **SQLite WAL v4**, **cero dependencias externas en el cliente**, integración **SAP PRD (DPAPI local)**, **reportes Excel/PDF/Impresión GDI+ corporativos de alta precisión** y **menús contextuales de clic derecho completos en todos los formularios**.

### Mejoras Clave (`v1.2.2` · Auditoría Integral)

- **Auditoría Integral de Ingeniería, Seguridad y Persistencia SQLite WAL v4 (`v1.2.2`):**
  - Migración automática no destructiva a esquema **v4** (`detalle_cotizacion` PK `(id_cotizacion, posicion)` + persistencia completa de `pedido_proforma`), inserciones `ON CONFLICT DO UPDATE` sin cascadas destructivas, asignación FIFO exacta por posición en recepciones multi-línea, correlativos atómicos y lector CSV **RFC-4180** / `Windows-1252`.
  - Arranque sin `DoEvents`, recuperación interactiva ante errores de BD, sonda UNC no bloqueante (`<= 1,2 s`), `AutoScaleMode.Dpi` en los 14 formularios, reinicio de cursores `BeginPrint` en `DirectPrintService` y protección atómica de perfiles/login RBAC (**41/41** pruebas aprobadas; véase [Auditoría Integral](docs/AUDITORIA_INTEGRAL.md)).
- **Exportables Excel (`.xlsx`), PDF e Impresión Directa GDI+ Corporativos Refinados:**
  - Banda corporativa azul marino oscuro (`#0B253A`) sin solapamientos con el wordmark **Cambiaso** proporcionado (`512x269`), ajuste garantizado a **1 página de ancho (`FitToPages(1, 0)`)** sin columnas partidas en ninguna hoja, alturas dinámicas por envoltura de texto, encabezados repetidos automáticamente en multipágina, formato numérico limpio (`#,##0` en enteros sin coma huérfana), soporte explícito de **descuentos negativos**, visualización completa de **tasas FX (`LIBRA/DKK -> USD -> EUR -> CLP`)**, firmas separadas con columna espaciadora y pie de página paginado.
- **Menús Contextuales (Clic Derecho) de Visualización, Impresión y CRUD en Todo el Sistema:**
  - Botón derecho sobre **cualquier grilla o formulario** abre inmediatamente acciones contextuales RBAC: **Visualizar Ficha / Detalle** (`EntityPreviewDialog`), **Previsualizar Impresión**, **Imprimir Directo** (`PrintDialog`), **CRUD completo** específico del módulo (**Nuevo**, **Editar**, **Duplicar**, **Moderar Estado**, **Eliminar**, **Adjuntar**, **Exportar**) y copia rápida de celdas/filas.
- **Flujo Prioritario Solicitudes PE / TE (`Ctrl+2`) + Panel Informes y Moderación (`Ctrl+3`):**
  - Acceso directo prioritario al editor de solicitudes Planta **PE** / **TE** desde el Dashboard y navegación lateral.
  - Panel **CRUD de Informes y Moderación (`PedidosGestionTab`)** con filtros multicriterio, moderación auditada de estados (`Activo`, `Pendiente`, `Completado`, `Anulado`), duplicación rápida hacia `PE` / `TE`, eliminación controlada e informes consolidados **Excel (`.xlsx`)**, **PDF** e **Impresión Directa GDI+**.
- **Conector SAP PRD (`192.168.3.87:3201` / `PRD` / `barriagada`) con DPAPI:**
  - Diálogo dedicado **SAP PRD** (`SapConexionDialog`) para prueba TCP en caliente y apertura directa de `ZMM_PAP` vía `sapshcut.exe`, almacenando opcionalmente la clave SAP cifrada por usuario Windows mediante **DPAPI (`crypt32.dll`)**.
- **Optimización Integral de Velocidad:**
  - SQLite WAL v4 afinado (`SqliteCacheMode.Private`, `cache_size = 32 MB`, `temp_store = MEMORY`, índices `COLLATE NOCASE` compuestos), consultas de tablero acotadas en SQL, carga masiva por lotes en grillas (`PopulateGridFast`), debounce de búsqueda en vivo (`220 ms`), pestañas diferidas en Catálogos y caché en memoria para PDF/Excel/GDI+.
- **Zero Dependencias & Migración Access `BDPañol.mdb`:**
  - No requiere .NET Runtime, Excel, Access Database Engine ni impresoras PDF en el equipo cliente. Audita e importa las **14 tablas** de `BDPañol.mdb` saneando **9.355 anomalías históricas**.
- **Empaquetado Dual:** Instalador Windows x64 **Inno Setup 7** (`SolicitudImportaciones_Setup_v1.2.2_x64_SelfContained.exe`) + Paquete **Portable ZIP** (`portable.flag`).

---

## Vistas del Sistema (Capturas Reales v1.2.2)

### Inicio de Sesión, Conector SAP PRD y Visualizador de Fichas
| Autenticación RBAC | Conector SAP PRD (DPAPI Local) | Visualizador Corporativo (`EntityPreviewDialog`) |
| :---: | :---: | :---: |
| ![Login](docs/screenshots/login.png) | ![SAP PRD](docs/screenshots/sap_conexion.png) | ![Visualizador](docs/screenshots/entity_preview.png) |

### Tablero Ejecutivo, Solicitudes PE/TE e Informes y Moderación
| Dashboard Ejecutivo (`Ctrl+1`) | Solicitudes Planta PE / TE (`Ctrl+2`) | Informes y Moderación CRUD (`Ctrl+3`) |
| :---: | :---: | :---: |
| ![Dashboard](docs/screenshots/dashboard.png) | ![Pedidos PE/TE](docs/screenshots/pedidos.png) | ![Informes y Moderación](docs/screenshots/gestion_pedidos.png) |

### Consulta SAP P020, Cotizaciones y Recepción en Bodega
| Consulta SAP P020 (`Ctrl+4`) | Solicitudes de Cotización (`Ctrl+5`) | Recepción en Bodega (`Ctrl+6`) |
| :---: | :---: | :---: |
| ![Consulta SAP](docs/screenshots/consulta_sap.png) | ![Cotizaciones](docs/screenshots/cotizaciones.png) | ![Recepción](docs/screenshots/recepciones.png) |

### Catálogos, Migración Access y Seguridad
| Catálogos y Firmantes (`Ctrl+7`) | Migración `BDPañol.mdb` → SQLite (`Ctrl+8`) | Seguridad RBAC y Auditoría (`Ctrl+9`) |
| :---: | :---: | :---: |
| ![Catálogos](docs/screenshots/catalogos.png) | ![Migración MDB](docs/screenshots/migracion_mdb.png) | ![Seguridad](docs/screenshots/seguridad.png) |

---

## Instalación y Uso Rápido (Usuario Final)

### Opción A — Instalador Corporativo Zero Dependencias (Recomendado)
1. Descargue **`SolicitudImportaciones_Setup_v1.2.2_x64_SelfContained.exe`** desde la sección [Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases) (ver detalles y SHA-256 en [Instalador/README.md](Instalador/README.md)).
2. Ejecute el asistente (no requiere permisos de administrador elevados; instala en `%LocalAppData%\Cambiaso\SolicitudImportaciones`).
3. Al iniciar por primera vez:
   - Administrador preconfigurado: **`barriagada`** / clave inicial **`Cambias0`** (cámbiela o adminístrela en **Clave** o **Seguridad y Auditoría (`Ctrl+9`)**).
   - Para configurar la clave local de **SAP PRD** (`Produccion_PE` `192.168.3.87`, usuario SAP `barriagada`), abra **SAP PRD** en la barra superior e ingrésela una sola vez (cifrada localmente con Windows DPAPI).
   - Para importar la historia productiva desde Microsoft Access, vaya a **Migración Access (`Ctrl+8`)**, seleccione **`BDPañol.mdb`**, pulse **Auditar BD** y luego **Migrar SQLite WAL**.

### Opción B — Paquete Portable (`portable.flag`)
1. Descargue y descomprima **`SolicitudImportaciones_Portable_v1.2.2_win-x64.zip`** en cualquier carpeta o unidad de red/USB con permisos de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. Al detectar **`portable.flag`**, el sistema guardará automáticamente `Config\appsettings.json`, `Data\solicitud_importaciones.db` y `Logs\` junto al ejecutable.

---

## Estructura del Repositorio

```text
SOLICITUD_IMPORTACIONES/
├── .github/workflows/           # Pipelines CI (.NET 11) y Release (Inno Setup 7)
├── docs/                        # Auditoría integral, manuales, arquitectura y capturas v1.2.2
├── installer/                   # Script Inno Setup 7, AssetBuilder GDI+ y assets v1.2.2
├── Instalador/                  # Artefactos finales Release, paquete portable y SHA-256
├── legacy/                      # Referencia histórica (conexion.udl y plantillas/macros .xls)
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

# Ejecutar las 41 pruebas (Unit, Integration, Functional, Stress/Benchmark, UI + RBAC)
dotnet test SolicitudImportaciones.sln -c Release --no-build

# Generar instalador Inno Setup 7 + paquete portable + checksums SHA-256
.\scripts\Build-Release.ps1
```

---

## Documentación Técnica Detallada

- [Auditoría Integral de Ingeniería, Seguridad y Calidad (`v1.2.2`)](docs/AUDITORIA_INTEGRAL.md)
- [Auditoría de BDPañol.mdb y Macros Legacy VBA](docs/AUDITORIA_BD_Y_LEGACY.md)
- [Arquitectura Limpia, Esquema SQLite WAL y Seguridad RBAC](docs/ARQUITECTURA.md)
- [Manual Funcional de Usuario](docs/MANUAL_FUNCIONAL.md)
- [Guía de Compilación, Pruebas y Despliegue](docs/COMPILACION_Y_DESPLIEGUE.md)
- [Reporte de Pruebas Automatizadas y Verificaciones](docs/REPORTE_PRUEBAS.md)
- [Registro de Cambios (`CHANGELOG.md`)](CHANGELOG.md)
- [Licencia (`LICENSE`)](LICENSE)
