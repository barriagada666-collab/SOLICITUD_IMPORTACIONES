# Solicitud de Importaciones v1.0.0 — Cambiaso Hnos. S.A.C.

<div align="center">

<img src="installer/assets/app_logo.png" alt="Logo Solicitud de Importaciones" width="112" />

**Sistema Corporativo de Gestión de Importaciones, Stock Crítico SAP P020, Cotizaciones y Recepción en Bodega**

![.NET 11](https://img.shields.io/badge/.NET-11.0%20WinForms%20x64-0B3C5D?style=for-the-badge)
![SQLite WAL v3](https://img.shields.io/badge/Database-SQLite%20WAL%20v3-0891B2?style=for-the-badge)
![Inno Setup 7](https://img.shields.io/badge/Installer-Inno%20Setup%207%20Zero--Dep-059669?style=for-the-badge)
![Tests](https://img.shields.io/badge/Automated%20Tests-18%2F18%20Passed-059669?style=for-the-badge)
![Version](https://img.shields.io/badge/Release-v1.0.0-C9A46E?style=for-the-badge)

</div>

---

## Descripción General

**Solicitud de Importaciones v1.0.0** moderniza y reemplaza íntegramente la plataforma legacy basada en Excel VBA (`Generacion de pedidos Repuestos P020.xls`, `Recepcion De Importaciones P020.xls`) y Microsoft Access (`BDPañol.mdb`), migrando toda la lógica de negocio a **.NET 11 (`net11.0-windows` WinForms x64)** con persistencia transaccional **SQLite WAL v3**, **cero dependencias externas en el cliente** y seguridad **RBAC**.

### Mejoras Clave Respecto al Sistema Legacy

- **Zero Dependencias:** No requiere instalar .NET Runtime, Microsoft Excel, Access Database Engine ni impresoras PDF para operar, consultar o exportar documentos `.xlsx` y `.pdf`.
- **Migración Integral con Saneamiento Automático de `BDPañol.mdb`:** Audita e importa las **14 tablas originales** (`8.982` repuestos, `1.315` pedidos `PE`/`TE`, `32.143` registros SAP, `8.130` costos, `51` grupos, `149` destinos, cotizaciones, recepciones y proformas) corrigiendo **9.355 anomalías históricas** (correlativo lexicográfico VBA tras `999` y outliers `1111397`, 32 líneas huérfanas de `DETALLE_PEDIDO`, literal `"cod sap"` en `COSTOS_ITEM`, inversión de tasas CLP 2013–2019 y artefacto `"0:00:00"` en N° Pedido SAP).
- **Seguridad Corporativa RBAC:** Hashing `PBKDF2-HMAC-SHA256` (`100.000` iteraciones), bloqueo temporal tras 5 intentos fallidos, **4 perfiles configurables** con **13 permisos granulares** y **bitácora inmutable de auditoría (`audit_log`)**.
- **Empaquetado Dual:** Instalador Windows x64 **Inno Setup 7** (`_Setup_v1.0.0_x64_SelfContained.exe`) + Paquete **Portable ZIP** (`portable.flag`).

---

## Vistas del Sistema (Capturas Reales v1.0.0)

### Inicio de Sesión y Tablero Ejecutivo
| Autenticación RBAC | Dashboard Ejecutivo (KPIs y Recientes) |
| :---: | :---: |
| ![Login](docs/screenshots/login.png) | ![Dashboard](docs/screenshots/dashboard.png) |

### Operación SAP P020, Cotizaciones y Pedidos PE/TE
| Consulta SAP P020 y Pendientes | Solicitudes de Cotización | Solicitudes Planta PE / TE |
| :---: | :---: | :---: |
| ![Consulta SAP](docs/screenshots/consulta_sap.png) | ![Cotizaciones](docs/screenshots/cotizaciones.png) | ![Pedidos PE/TE](docs/screenshots/pedidos.png) |

### Bodega, Catálogos, Migración Access y Seguridad
| Recepción en Bodega e Ingresos SAP | Catálogos y Firmantes PE / TE | Migración `BDPañol.mdb` → SQLite | Seguridad RBAC y Auditoría |
| :---: | :---: | :---: | :---: |
| ![Recepción](docs/screenshots/recepciones.png) | ![Catálogos](docs/screenshots/catalogos.png) | ![Migración MDB](docs/screenshots/migracion_mdb.png) | ![Seguridad](docs/screenshots/seguridad.png) |

---

## Instalación y Uso Rápido (Usuario Final)

### Opción A — Instalador Corporativo Zero Dependencias (Recomendado)
1. Descargue **`SolicitudImportaciones_Setup_v1.0.0_x64_SelfContained.exe`** desde la sección [Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases).
2. Ejecute el asistente (no requiere permisos de administrador elevados; instala en `%LocalAppData%\Cambiaso\SolicitudImportaciones`).
3. Al iniciar por primera vez:
   - Usuario inicial administrador: **`barriagada`** (contraseña predeterminada **`Cambias0`** — cámbiela desde el botón **Clave** en la barra superior).
   - Para importar la historia productiva desde Microsoft Access, vaya a **Migración Access (`Ctrl+7`)**, seleccione **`BDPañol.mdb`**, pulse **Auditar BD** y luego **Migrar SQLite WAL**.

### Opción B — Paquete Portable (`portable.flag`)
1. Descargue y descomprima **`SolicitudImportaciones_Portable_v1.0.0_win-x64.zip`** en cualquier carpeta o unidad de red/USB con permisos de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. Al detectar **`portable.flag`**, el sistema guardará automáticamente `Config\appsettings.json`, `Data\solicitud_importaciones.db` y `Logs\` junto al ejecutable.

---

## Estructura del Repositorio

```text
SOLICITUD_IMPORTACIONES/
├── .github/workflows/           # Pipelines CI (.NET 11) y Release (Inno Setup 7)
├── docs/                        # Manuales, auditoría BDPañol.mdb, arquitectura y capturas
├── installer/                   # Script Inno Setup 7, AssetBuilder GDI+ y assets v1.0.0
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

# Ejecutar las 18 pruebas (Unit, Integration, Functional, Stress, UI + RBAC)
dotnet test SolicitudImportaciones.sln -c Release --no-build

# Generar instalador Inno Setup 7 + paquete portable + checksums SHA-256
.\scripts\Build-Release.ps1
```

---

## Documentación Técnica Detallada

- [Auditoría de BDPañol.mdb y Macros Legacy VBA](docs/AUDITORIA_BD_Y_LEGACY.md)
- [Arquitectura Limpia, Esquema SQLite WAL y Seguridad RBAC](docs/ARQUITECTURA.md)
- [Manual Funcional de Usuario](docs/MANUAL_FUNCIONAL.md)
- [Guía de Compilación, Pruebas y Despliegue](docs/COMPILACION_Y_DESPLIEGUE.md)
- [Reporte de Pruebas Automatizadas y Verificaciones](docs/REPORTE_PRUEBAS.md)
- [Registro de Cambios (`CHANGELOG.md`)](CHANGELOG.md)
- [Licencia (`LICENSE`)](LICENSE)
