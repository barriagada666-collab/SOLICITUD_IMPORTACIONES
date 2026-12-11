# Entrega Oficial Release v1.3.0 — Solicitud de Importaciones

**Versión:** `v1.3.0`  
**Fecha de Lanzamiento:** `11-12-2026`  
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones  
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución (`Instalador/`)

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | :---: | :--- |
| **`SolicitudImportaciones_Setup_v1.3.0_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,52 MB | `a855d36532d1a269f6c14a889c874504bd337d67f851363a6a4fe44388fa39dd` |
| **`SolicitudImportaciones_Portable_v1.3.0_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,73 MB | `82b10b2545f8c7f771b2b2ba42ec26bd3fb89a6559ad696bc1db3d5c076aaed7` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | < 1 KB | Ver archivo adjunto en Release |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.3.0_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.3.0).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.3.0_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador (instala por defecto en `%LocalAppData%\Cambiaso\SolicitudImportaciones` sin requerir privilegios de administrador elevados).
4. Inicie la aplicación e ingrese con la cuenta administrativa configurada **`barriagada`** / **`Cambias0`** (modifíquela desde el botón **Clave** o **Seguridad y Auditoría `Ctrl+8`**).

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.3.0_win-x64.zip`** en una carpeta local o unidad USB/red.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL v3) y `Logs\` aislados dentro de la misma carpeta portable.

---

## Novedades Destacadas de `v1.3.0`

- **Limpieza Integral del Proyecto y Retiro de Consulta SAP:** Se eliminaron `ConsultaSapTab`, `SapConexionDialog`, `SapStockExcelReader`, `SapGuiConnectorService` y `ExcelDataReader`, simplificando el sistema en **8 módulos productivos (`Ctrl+1` .. `Ctrl+8`)** y **12 permisos RBAC** con migración automática no destructiva a **esquema interno v5** sobre **SQLite WAL v3**.
- **Informes y Moderación CRUD (`Ctrl+3`) Optimizado:** Filtro de fechas activado por defecto (y al pulsar **Limpiar**) desde el **1° día del mes en curso hasta hoy**, validación fluida al editar fechas y columnas ensanchadas (`Planta`, `Líneas`, `Creado Por`, `Fecha`) sin recortes en títulos.
- **41/41 pruebas automatizadas aprobadas** en `Debug` (`31 s`) y `Release` (`26 s`) (`0 errores, 0 advertencias`, compilación estricta `WarningLevel=9999` + `TreatWarningsAsErrors=true`).
