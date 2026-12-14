# Release v1.4.7 — Solicitud de Importaciones

**Versión:** `v1.4.7`<br>
**Fecha de Lanzamiento:** `14-12-2026`<br>
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones<br>
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución

Los artefactos se generan automáticamente por GitHub Actions al publicar el tag `v1.4.7`:

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | ---: | :--- |
| **`SolicitudImportaciones_Setup_v1.4.7_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,62 MB | `493f67e64829dd05389e389cf59072d7930ed370f0f37df17f90dbef42045061` |
| **`SolicitudImportaciones_Portable_v1.4.7_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,86 MB | `9ec27d5b3653e426a6b73443f3e7751eb0e122350593346ae5b41abb01b6f2b5` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | — | — |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.4.7_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.4.7_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador: el asistente preguntará siempre la carpeta de destino (por defecto **`C:\Temp\SolicitudImportaciones\`**), sin requerir permisos de administrador elevados.
4. **Alta inicial:** en una base nueva, cree el primer administrador con usuario y contraseña propios. No existe credencial predeterminada. En bases existentes, la primera entrada después de actualizar solicita cambiar la clave de la cuenta heredada `barriagada`.

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.4.7_win-x64.zip`** en una carpeta local o unidad de red/USB con permiso de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL) y `Logs\` dentro de la carpeta portable.

---

## Novedades Destacadas de `v1.4.7`

- **Dashboard Ejecutivo Modernizado (8 Tarjetas KPI Corporativas):**
  - Solicitudes por planta (**PE** / **TE**) **Este Mes** y **Año en Curso** con montos CLP a 3 decimales.
  - **Proveedor Principal** con más solicitudes (monto CLP y Top 3 en tooltip).
  - **Cantidad por Tipo de Trámite** (`Repuesto`, `Instalación Inmediata`, `Instalación Inmediata Urgente`).
  - **Análisis de Proformas** (`Proformas distintas`, `Con archivo adjunto` y `Pedidos asociados`).
  - **Control Bodega, SAP y Maestro** (`Líneas pendientes`, `Recibidas`, `Pedidos sin N° SAP` e `Ítems`).
- **Reordenamiento de Barra Lateral (`MainForm`):** **Análisis Proformas (`Ctrl+4`)** se ubica justo debajo de **Informes y Moderación (`Ctrl+3`)**, con navegación tipada libre de índices fijos.
- **Vista Previa en Memoria con Selector de Impresora (`v1.4.6`)**, soporte completo de descuentos históricos (`v1.4.5`) y CRUD completo de usuarios (`v1.4.4`).
- **60/60 pruebas automatizadas** aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores con `WarningLevel=9999` y `TreatWarningsAsErrors=true`.

Consulte el [CHANGELOG completo](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/CHANGELOG.md) y la [auditoría](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/AUDITORIA.md).
