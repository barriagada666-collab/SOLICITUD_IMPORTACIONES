# Entrega Oficial Release v1.2.1 — Solicitud de Importaciones

**Versión:** `v1.2.1`  
**Fecha de Lanzamiento:** `01-12-2026`  
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones  
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución (`Instalador/`)

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | :---: | :--- |
| **`SolicitudImportaciones_Setup_v1.2.1_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,50 MB | `795a5be2af86e6eff6e45fc6c96dfb34173529f7761884874492174fdc6d70ac` |
| **`SolicitudImportaciones_Portable_v1.2.1_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,76 MB | `66e7eea3d89b17b38a3cb7c7aa5c1f98d7f0199266ac1a055a2dc3688347f21c` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | < 1 KB | Ver archivo adjunto en Release |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.2.1_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases/tag/v1.2.1).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.2.1_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador (instala por defecto en `%LocalAppData%\Cambiaso\SolicitudImportaciones` sin requerir privilegios de administrador elevados).
4. Inicie la aplicación e ingrese con la cuenta administrativa configurada **`barriagada`** / **`Cambias0`** (modifíquela desde el botón **Clave** o **Seguridad y Auditoría `Ctrl+9`**).
5. Opcionalmente configure su clave de **SAP PRD (`Produccion_PE` · `192.168.3.87:3201`)** desde el botón **SAP PRD** en la barra superior (se cifra localmente por usuario Windows mediante **DPAPI**).

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.2.1_win-x64.zip`** en una carpeta local o unidad USB/red.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL v3) y `Logs\` aislados dentro de la misma carpeta portable.

---

## Novedades Destacadas de `v1.2.1`

- **Exportaciones Excel (`.xlsx`), PDF e Impresión GDI+ Corporativas Refinadas:** Banda naval `#0B253A` de alto contraste sin solapamientos ni líneas divisorias intermedias, wordmark **Cambiaso** proporcionado (`512x269`), ajuste garantizado a **1 página de ancho (`FitToPages(1, 0)`)** sin columnas cortadas, alturas dinámicas por texto envuelto, repetición automática de encabezados en páginas 2+, descuentos negativos visibles en PDF/Print/Excel, tasas FX completas (`LIBRA/DKK -> USD -> EUR -> CLP`), cantidades enteras sin coma decimal huérfana y pie de página paginado.
- **Clic Derecho Completo en Todos los Formularios y Grillas (`ContextMenuHelper` + `EntityPreviewDialog`):** Acceso directo en todas las vistas a **Visualizar Ficha / Detalle**, **Previsualizar Impresión**, **Imprimir Directo** (`PrintDialog`), acciones **CRUD** contextuales por perfil RBAC y copia rápida al portapapeles.
- **Prioridad Operativa PE / TE + Moderación CRUD (`Ctrl+2` / `Ctrl+3`) + SAP PRD DPAPI + SQLite WAL Optimizado.**
- **22/22 pruebas automatizadas aprobadas** en `Debug` y `Release` (`0 errores, 0 advertencias`).
