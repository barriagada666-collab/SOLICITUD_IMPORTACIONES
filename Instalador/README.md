# Entrega Oficial Release v1.2.0 — Solicitud de Importaciones

**Versión:** `v1.2.0`  
**Fecha de Lanzamiento:** `01-12-2026`  
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones  
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución (`Instalador/`)

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | :---: | :--- |
| **`SolicitudImportaciones_Setup_v1.2.0_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,50 MB | `cab56ad29afbe3cfc75a3d21fa7f4e67ff0da41e25467db0d663071cfb6141d5` |
| **`SolicitudImportaciones_Portable_v1.2.0_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,76 MB | `2091e769e6dea6403476ccdec9dfef258022c5de1f8e61b6e969c80bccf6fd12` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | < 1 KB | Ver archivo adjunto en Release |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.2.0_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.2.0).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.2.0_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador (instala por defecto en `%LocalAppData%\Cambiaso\SolicitudImportaciones` sin requerir privilegios de administrador elevados).
4. Inicie la aplicación e ingrese con la cuenta administrativa configurada **`barriagada`** / **`Cambias0`** (modifíquela desde el botón **Clave** o **Seguridad y Auditoría `Ctrl+9`**).
5. Opcionalmente configure su clave de **SAP PRD (`Produccion_PE` · `192.168.3.87:3201`)** desde el botón **SAP PRD** en la barra superior (se cifra localmente por usuario Windows mediante **DPAPI**).

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.2.0_win-x64.zip`** en una carpeta local o unidad USB/red.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL v3) y `Logs\` aislados dentro de la misma carpeta portable.

---

## Novedades Destacadas de `v1.2.0`

- **Clic Derecho Completo en Todos los Formularios y Grillas (`ContextMenuHelper` + `EntityPreviewDialog`):** Acceso directo en todas las vistas a **Visualizar Ficha / Detalle**, **Previsualizar Impresión**, **Imprimir Directo** (`PrintDialog`), acciones **CRUD** contextuales por perfil RBAC y copia rápida al portapapeles.
- **Motor Universal de Vista Previa e Impresión GDI+ (`DirectPrintService`):** Impresión corporativa para **Solicitudes PE/TE**, **Informes Consolidados**, **Cotizaciones** (incluye botón **Imprimir**), cualquier **Grilla** y cualquier **Ficha de Formulario**.
- **Prioridad Operativa PE / TE + Moderación CRUD (`Ctrl+2` / `Ctrl+3`) + SAP PRD DPAPI + SQLite WAL Optimizado.**
- **21/21 pruebas automatizadas aprobadas** (incluye auditoría automática de menús contextuales y renderizado GDI+) en `Debug` y `Release` (`0 errores, 0 advertencias`).
