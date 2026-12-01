# Entrega Oficial Release v1.1.0 — Solicitud de Importaciones

**Versión:** `v1.1.0`  
**Fecha de Lanzamiento:** `01-12-2026`  
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones  
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución (`Instalador/`)

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | :---: | :--- |
| **`SolicitudImportaciones_Setup_v1.1.0_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,48 MB | `ace6bf2ca466de7b03c03818c87c5c4f5958735abf7ac7fdf7504b4837ac8e51` |
| **`SolicitudImportaciones_Portable_v1.1.0_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,74 MB | `d58105e86c1fb287a5c898003112c4cb1ea18bec674ec9cacc4d26e7cf5c6ab9` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | < 1 KB | Ver archivo adjunto en Release |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.1.0_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.1.0).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.1.0_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador (instala por defecto en `%LocalAppData%\Cambiaso\SolicitudImportaciones` sin requerir privilegios de administrador elevados).
4. Inicie la aplicación e ingrese con la cuenta administrativa configurada **`barriagada`** / **`Cambias0`** (modifíquela desde el botón **Clave** o **Seguridad y Auditoría `Ctrl+9`**).
5. Opcionalmente configure su clave de **SAP PRD (`Produccion_PE` · `192.168.3.87:3201`)** desde el botón **SAP PRD** en la barra superior (se cifra localmente por usuario Windows mediante **DPAPI**).

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.1.0_win-x64.zip`** en una carpeta local o unidad USB/red.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL v3) y `Logs\` aislados dentro de la misma carpeta portable.

---

## Novedades Destacadas de `v1.1.0`

- **Prioridad Operativa PE / TE + Panel CRUD Informes y Moderación (`Ctrl+3`):** Edición prioritaria `Solicitudes PE / TE` (`Ctrl+2`), filtros multicriterio, moderación auditada de estados (`MODERAR_ESTADO`), duplicación hacia `PE`/`TE`, eliminación controlada e informes consolidados **Excel / PDF / Impresión Directa GDI+**.
- **Conector SAP PRD (`192.168.3.87:3201` / `ZMM_PAP`) con DPAPI Local:** Prueba TCP y lanzamiento directo SAP GUI (`sapshcut.exe`) cifrando credenciales localmente en Windows DPAPI (cero secretos en código/Git).
- **Optimización Integral de Velocidad:** SQLite WAL v3 (`cache_size = 32 MB`, `temp_store = MEMORY`, índices `COLLATE NOCASE` compuestos), `PopulateGridFast`, búsqueda live 220 ms, carga diferida de pestañas en Catálogos y caché en exportadores PDF/Excel.
- **21/21 pruebas automatizadas aprobadas** en compilación limpia Debug y Release (`0 errores, 0 advertencias`).
