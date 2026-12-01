# Entrega Oficial Release v1.0.0 — Solicitud de Importaciones

**Versión:** `v1.0.0`  
**Fecha de Lanzamiento:** `01-12-2026`  
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones  
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución (`Instalador/`)

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | :---: | :--- |
| **`SolicitudImportaciones_Setup_v1.0.0_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,46 MB | `988089c4721c36711c01ee96768a9056866862d2164e62b0efd4cda1f85e057c` |
| **`SolicitudImportaciones_Portable_v1.0.0_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,71 MB | `ad0087d357526f3b8557407e8b9b6e6c22ca014a20e7c74379f77ec4194dd171` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | < 1 KB | Ver archivo adjunto en Release |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.0.0_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.0.0).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.0.0_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador (instala por defecto en `%LocalAppData%\Cambiaso\SolicitudImportaciones` sin requerir privilegios de administrador elevados).
4. Inicie la aplicación e ingrese con la credencial administrativa inicial **`barriagada`** / **`Cambias0`** (modifíquela inmediatamente desde el botón **Clave**).

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.0.0_win-x64.zip`** en una carpeta local o unidad USB/red.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL v3) y `Logs\` aislados dentro de la misma carpeta portable.

---

## Novedades Destacadas de `v1.0.0`

- Migración completa desde macros Excel VBA + `BDPañol.mdb` hacia **.NET 11 WinForms x64** + **SQLite WAL v3**.
- Auditoría e importación integral de las **14 tablas** históricas de `BDPañol.mdb` con saneamiento automático de **9.355 anomalías** (correlativos VBA tras `999` / outliers `1111397`, 32 líneas huérfanas de detalle, literal `"cod sap"`, swap tasas 2013–2019 y `"0:00:00"` en SAP PO).
- Exportación nativa sin Office a **Excel (`.xlsx`)** y **PDF** para Planta PE, Planta TE, Cotizaciones, Stock Pendiente, Recepciones y Auditoría.
- Seguridad RBAC completa (`PBKDF2-SHA256`, bloqueo temporal, 4 roles, 13 permisos y bitácora inmutable).
- **18/18 pruebas automatizadas aprobadas** en compilación limpia Debug y Release (`0 errores, 0 advertencias`).
