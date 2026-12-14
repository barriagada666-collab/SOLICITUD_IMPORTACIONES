# Release v1.4.6 — Solicitud de Importaciones

**Versión:** `v1.4.6`<br>
**Fecha de Lanzamiento:** `14-12-2026`<br>
**Organización:** Cambiaso Hnos. S.A.C. — Departamento de Mantención e Importaciones<br>
**Plataforma Objetivo:** Windows 10 / Windows 11 x64 (`net11.0-windows`, Self-Contained Zero Dependencias)

---

## Paquetes de Distribución

Los artefactos se generan automáticamente por GitHub Actions al publicar el tag `v1.4.6`:

| Artefacto | Tipo | Tamaño | SHA-256 |
| :--- | :--- | ---: | :--- |
| **`SolicitudImportaciones_Setup_v1.4.6_x64_SelfContained.exe`** | Instalador Inno Setup 7 (Zero Dependencias) | 48,62 MB | `b4aadb67d42c8f29f268e7af072a63c266820bc8ddd25825fbdd44962dec5586` |
| **`SolicitudImportaciones_Portable_v1.4.6_win-x64.zip`** | Paquete Portable Autónomo (`portable.flag`) | 67,86 MB | `44353bdeb1c9390e1da6702a81b4aacaa3903d539c5dc40a492641a67c936d0e` |
| **`checksums_sha256.txt`** | Sumas de verificación SHA-256 | — | — |

---

## Instalación Zero-Dependencias (Sin .NET ni Excel Instalado)

1. Descargue **`SolicitudImportaciones_Setup_v1.4.6_x64_SelfContained.exe`** desde la sección [GitHub Releases](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/releases).
2. Verifique opcionalmente la integridad en PowerShell:
   ```powershell
   Get-FileHash .\SolicitudImportaciones_Setup_v1.4.6_x64_SelfContained.exe -Algorithm SHA256
   ```
3. Ejecute el instalador: el asistente preguntará siempre la carpeta de destino (por defecto **`C:\Temp\SolicitudImportaciones\`**), sin requerir permisos de administrador elevados.
4. **Alta inicial:** en una base nueva, cree el primer administrador con usuario y contraseña propios. No existe credencial predeterminada. En bases existentes, la primera entrada después de actualizar solicita cambiar la clave de la cuenta heredada `barriagada`.

## Uso del Paquete Portable

1. Descomprima **`SolicitudImportaciones_Portable_v1.4.6_win-x64.zip`** en una carpeta local o unidad de red/USB con permiso de escritura.
2. Ejecute **`SolicitudImportaciones.exe`**. La presencia de **`portable.flag`** mantiene `Config\`, `Data\solicitud_importaciones.db` (SQLite WAL) y `Logs\` dentro de la carpeta portable.

---

## Novedades Destacadas de `v1.4.6`

- **Vista Previa Instantánea en Memoria (`CorporatePrintPreviewDialog`) y Selector de Impresora (`Microsoft Print to PDF`):** elimina por completo los congelamientos causados por impresoras de red predeterminadas con error o fuera de línea; renderiza las páginas GDI+ en memoria (< 200 ms) sin tocar el Print Spooler e incluye selector de impresora (priorizando **Microsoft Print to PDF**), impresión directa a elegida, botón **Elegir Impresora...** (`PrintDialog`), paginación y zoom.
- **Soporte Real de Descuentos Históricos y Optimización SQLite v8 (`v1.4.5`):** líneas de descuento heredadas de `BDPañol.mdb` (`PE-336`, `PE-601`, `PE-953`), índices dedicados en SQLite WAL v3 y cancelación de consultas en vuelo.
- **Administración CRUD Completa de Usuarios (`v1.4.4`) y Análisis de Proformas (`Ctrl+9`)**, separación **`Prev. Solicitud` vs `Prev. Ficha` (`v1.4.3`)** y lector dual Access x64/x32 (`v1.4.1`).
- **59/59 pruebas automatizadas** aprobadas en `Debug` y `Release`; `0` advertencias y `0` errores con `WarningLevel=9999` y `TreatWarningsAsErrors=true`.

Consulte el [CHANGELOG completo](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/CHANGELOG.md) y la [auditoría](https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES/blob/main/AUDITORIA.md).
